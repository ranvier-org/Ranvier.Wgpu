module Ranvier.Wgpu.Build.Bindings

open System
open System.Collections.Generic
open System.Globalization
open System.IO
open System.Text.Json
open System.Text.RegularExpressions

let private normalize (value: string) =
    Regex.Replace (value.Trim (), @"\s+", " ")

let private group index (m: Match) =
    m.Groups[int index].Value.Trim()

let private matches pattern source =
    Regex.Matches (source, pattern, RegexOptions.Singleline)

let private clean source =
    let mutable continuation = false

    let stripped =
        Regex.Replace (Regex.Replace (source, @"/\*.*?\*/", " ", RegexOptions.Singleline), @"//[^\n]*", " ")

    stripped.Split ('\n')
    |> Array.filter (fun line ->
        let line = line.Trim ()
        let directive = continuation || line.StartsWith ("#")
        continuation <- directive && line.EndsWith ("\\")
        not directive)
    |> String.concat "\n"
    |> fun str ->
        Regex.Replace (
            str,
            @"\b(WGPU_EXPORT|WGPU_ENUM_ATTRIBUTE|WGPU_STRUCTURE_ATTRIBUTE|WGPU_FUNCTION_ATTRIBUTE|WGPU_OBJECT_ATTRIBUTE|WGPU_NULLABLE)\b",
            " "
        )

let private fields (body: string) =
    body.Split (
        ';',
        StringSplitOptions.TrimEntries
        ||| StringSplitOptions.RemoveEmptyEntries
    )
    |> Array.choose (fun stmt ->
        let m = Regex.Match (stmt, @"^(.*?)([A-Za-z_]\w*)$", RegexOptions.Singleline)

        if m.Success then
            Some (group 2 m, normalize (group 1 m))
        else
            None)

let private parameters (body: string) =
    if body = "" || body = "void" then
        [||]
    else
        body.Split (',')
        |> Array.mapi (fun index value ->
            let value = normalize value
            let m = Regex.Match (value, @"^(.*?)([A-Za-z_]\w*)$")

            if m.Success && group 1 m <> "" then
                group 2 m, group 1 m
            else
                "arg" + string index, value)

let private evaluate (env: Dictionary<string, uint64>) (expression: string) =
    let expr =
        Regex.Replace (expression, @"\((?:u?int(?:8|16|32|64)_t|WGPUFlags)\)", "")

    let tokens =
        Regex.Matches (expr, @"0[xX][\da-fA-F]+[uUlL]*|\d+[uUlL]*|[A-Za-z_]\w*|<<|>>|\S")

    let mutable pos = 0

    let peek () =
        if pos < tokens.Count then tokens[pos].Value else ""

    let take () =
        let token = peek ()

        if token = "" then
            invalidArg "expression" ("Incomplete constant: " + expression)

        pos <- pos + 1
        token

    let precedence =
        function
        | "|" -> 1
        | "^" -> 2
        | "&" -> 3
        | "<<"
        | ">>" -> 4
        | "+"
        | "-" -> 5
        | "*"
        | "/"
        | "%" -> 6
        | _ -> 0

    let apply op (a: uint64) (b: uint64) =
        match op with
        | "|" -> a ||| b
        | "^" -> a ^^^ b
        | "&" -> a &&& b
        | "<<" -> a <<< int b
        | ">>" -> a >>> int b
        | "+" -> a + b
        | "-" -> a - b
        | "*" -> a * b
        | "/" -> a / b
        | "%" -> a % b
        | _ -> invalidArg "expression" ("Unknown operator " + op)

    let rec parse minimum =
        let mutable value = operand ()

        while precedence (peek ()) >= minimum do
            let op = take ()
            value <- apply op value (parse (precedence op + 1))

        value

    and operand () =
        match take () with
        | "(" ->
            let value = parse 1

            if take () <> ")" then
                invalidArg "expression" ("Unbalanced constant: " + expression)

            value
        | "~" -> ~~~(operand ())
        | "+" -> operand ()
        | "-" -> 0UL - operand ()
        | name when env.ContainsKey name -> env[name]
        | atom ->
            let digits = atom.TrimEnd ('u', 'U', 'l', 'L')

            if digits.StartsWith ("0x", StringComparison.OrdinalIgnoreCase) then
                UInt64.Parse (digits.Substring (2), NumberStyles.HexNumber, CultureInfo.InvariantCulture)
            else
                UInt64.Parse (digits, CultureInfo.InvariantCulture)

    let value = parse 1

    if pos <> tokens.Count then
        invalidArg "expression" ("Unexpected token in constant: " + expression)

    value

let generate root =
    let path (relative: string) =
        Path.Combine (root, relative)

    use cfg = JsonDocument.Parse (File.ReadAllText (path "tools/type_map.json"))

    let table key =
        cfg.RootElement.GetProperty(key: string).EnumerateObject()
        |> Seq.map (fun prop -> prop.Name, prop.Value.GetString ())
        |> Map.ofSeq

    let primitives = table "primitives"
    let keywords = table "fsharpKeywords"

    let reserved =
        "match return use rec mutable struct sig upcast downcast lazy assert asr land lor lsl lsr lxor mod".Split(' ')
        |> Set.ofArray

    let safe name =
        if
            keywords.ContainsKey (name)
            || reserved.Contains (name)
        then
            name + "_"
        else
            name

    let pascal (name: string) =
        defaultArg
            (Map.tryFind name keywords)
            (name.Substring(0, 1).ToUpperInvariant()
             + name.Substring (1))

    let overrides =
        cfg.RootElement.GetProperty("structOverrides").EnumerateObject()
        |> Seq.map (fun prop ->
            prop.Name,
            prop.Value.EnumerateArray ()
            |> Seq.map (fun entry -> entry[0].GetString(), entry[1].GetString())
            |> Seq.toArray)
        |> Map.ofSeq

    let source =
        [ "webgpu.h"; "wgpu.h" ]
        |> List.map (fun name -> File.ReadAllText (path ("headers/webgpu/" + name)))
        |> String.concat "\n"
        |> clean

    let handles =
        matches @"typedef\s+struct\s+\w+\s*\*\s*(\w+)\s*;" source
        |> Seq.map (group 1)
        |> Set.ofSeq

    let aliases =
        matches @"typedef\s+([A-Za-z0-9_]+)\s+([A-Za-z0-9_]+)\s*;" source
        |> Seq.filter (fun m -> not (List.contains (group 1 m) [ "struct"; "enum"; "union" ]))
        |> Seq.map (fun m -> group 2 m, group 1 m)
        |> Map.ofSeq

    let enums = Dictionary<string, string array>()

    for m in matches @"typedef\s+enum\s+(\w+)?\s*\{([^}]*)\}\s*(\w+)\s*;" source do
        enums[group 3 m] <-
            (group 2 m)
                .Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries
                    ||| StringSplitOptions.TrimEntries
                )

    let callbacks = Dictionary<string, string * (string * string) array>()

    for m in matches @"typedef\s+([^;(]+?)\s*\(\s*\*\s*(\w+)\s*\)\s*\(([^)]*)\)\s*;" source do
        callbacks[group 2 m] <- group 1 m, parameters (group 3 m)

    let structs = Dictionary<string, (string * string) array>()
    let head = Regex (@"typedef\s+struct\s+(\w+)?\s*\{")
    let tail = Regex (@"\G\s*(\w+)\s*;")
    let mutable pos = 0

    while pos < source.Length do
        let m = head.Match (source, pos)

        if not m.Success then
            pos <- source.Length
        else
            let start = m.Index + m.Length
            pos <- start
            let mutable depth = 1

            while depth > 0 && pos < source.Length do
                match source[pos] with
                | '{' -> depth <- depth + 1
                | '}' -> depth <- depth - 1
                | _ -> ()

                pos <- pos + 1

            if depth <> 0 then
                failwith "Unterminated C struct declaration"

            let trailing = tail.Match (source, pos)

            if trailing.Success then
                structs[group 1 trailing] <- fields (source.Substring (start, pos - start - 1))
                pos <- pos + trailing.Length

    let rec resolve (value: string) =
        let t = normalize (value.Replace("const", " ").Replace("struct", " "))

        if t.Contains ('*') then
            "nativeint"
        elif primitives.ContainsKey (t) then
            primitives[t]
        elif handles.Contains (t) || callbacks.ContainsKey (t) then
            "nativeint"
        elif enums.ContainsKey (t) then
            "uint32"
        elif aliases.ContainsKey (t) then
            resolve aliases[t]
        elif
            structs.ContainsKey (t)
            || overrides.ContainsKey (t)
        then
            t
        else
            failwith $"Unmapped C type: {value}"

    let ordered = ResizeArray<string>()
    let visited = HashSet<string>()

    let rec visit name =
        if visited.Add (name) then
            if not (overrides.ContainsKey (name)) then
                for _, ctype in structs[name] do
                    let t = resolve ctype

                    if
                        structs.ContainsKey (t)
                        || overrides.ContainsKey (t)
                    then
                        visit t

            ordered.Add name

    for name in structs.Keys do
        visit name

    let lines = ResizeArray<string>()
    let add = lines.Add

    let literal name value =
        add "    [<Literal>]"
        add ("    let " + name + " = " + value)

    let section title =
        add "    // -----------------------------------------------------------------------"
        add ("    // " + title)
        add "    // -----------------------------------------------------------------------"

    add "// <auto-generated>"
    add "// Generated from headers/webgpu/{webgpu.h,wgpu.h} and tools/type_map.json."
    add "// Run ./build.sh bindings after upgrading wgpu-native."
    add "// </auto-generated>"

    add (
        "namespace "
        + cfg.RootElement.GetProperty("namespace").GetString()
    )

    add ""
    add "open System"
    add "open System.Runtime.InteropServices"
    add "open System.Text"
    add ""
    add "[<AutoOpen>]"
    add "module WgpuGenerated ="

    literal
        "WgpuDllName"
        ("\""
         + cfg.RootElement.GetProperty("dllName").GetString()
         + "\"")

    add ""
    literal "WGPU_FALSE" "0u"
    literal "WGPU_TRUE" "1u"

    for name in
        [
            "ARRAY_LAYER_COUNT_UNDEFINED"
            "COPY_STRIDE_UNDEFINED"
            "DEPTH_SLICE_UNDEFINED"
            "LIMIT_U32_UNDEFINED"
            "LIMIT_U64_UNDEFINED"
            "MIP_LEVEL_COUNT_UNDEFINED"
            "QUERY_SET_INDEX_UNDEFINED"
            "WHOLE_SIZE"
        ] do
        literal
            ("WGPU_" + name)
            (if
                 name = "LIMIT_U64_UNDEFINED"
                 || name = "WHOLE_SIZE"
             then
                 "0xFFFFFFFFFFFFFFFFuL"
             else
                 "0xFFFFFFFFu")

    add "    let WGPU_STRLEN = unativeint UInt64.MaxValue"
    add "    let WGPU_WHOLE_MAP_SIZE = unativeint UInt64.MaxValue"
    add ""

    section (
        "Enum Constants ("
        + string enums.Count
        + " enums)"
    )

    let constants = Dictionary<string, uint64>()

    for items in enums.Values do
        let mutable next = 0UL

        for entry in items do
            let kv = entry.Split ('=', 2, StringSplitOptions.TrimEntries)
            let value = if kv.Length = 2 then evaluate constants kv[1] else next
            next <- value + 1UL

            if constants.TryAdd (kv[0], value) then
                literal kv[0] ("0x" + (uint32 value).ToString("X8") + "u")

    add ""

    let flags =
        matches @"static\s+const\s+(\w+)\s+(\w+)\s*=\s*([^;]+);" source
        |> Seq.distinctBy (group 2)
        |> Seq.toArray

    section (
        "64-Bit Flag Constants ("
        + string flags.Length
        + " flags)"
    )

    for m in flags do
        let name = group 2 m
        let value = evaluate constants (group 3 m)
        constants[name] <- value
        literal name ("0x" + value.ToString ("X16") + "uL")

    add ""

    section (
        "Blittable Sequential Structs ("
        + string ordered.Count
        + " structs, NativeAOT-safe)"
    )

    for name in ordered do
        add "    [<Struct; StructLayout(LayoutKind.Sequential)>]"
        add ("    type " + name + " =")

        let fsFields =
            match Map.tryFind name overrides with
            | Some mapped -> mapped
            | None ->
                structs[name]
                |> Array.map (fun (n, t) -> pascal n, resolve t)

        for field, t in fsFields do
            add ("        val mutable " + field + ": " + t)

        if name = "WGPUStringView" then
            add "        static member Null ="
            add "            let mutable v = WGPUStringView()"
            add "            v.Data <- 0n"
            add "            v.Length <- WGPU_STRLEN"
            add "            v"
            add "        static member Empty = WGPUStringView()"
            add "        member this.AsString() ="
            add "            if this.Data = 0n || this.Length = 0un then \"\""
            add "            elif this.Length = WGPU_STRLEN then Marshal.PtrToStringUTF8(this.Data) |> Option.ofObj |> Option.defaultValue \"\""
            add "            else Marshal.PtrToStringUTF8(this.Data, int this.Length)"

        add ""

    section (
        "Unmanaged Cdecl Callback Delegates ("
        + string callbacks.Count
        + " callbacks)"
    )

    for KeyValue (name, (ret, args)) in callbacks do
        let signature =
            if args.Length = 0 then
                "unit"
            else
                args
                |> Array.map (fun (n, t) -> safe n + ": " + resolve t)
                |> String.concat " * "

        add "    [<UnmanagedFunctionPointer(CallingConvention.Cdecl)>]"

        add (
            "    type "
            + name
            + " = delegate of "
            + signature
            + " -> "
            + resolve ret
        )

    add ""

    let functions =
        matches @"(?:WGPU_EXPORT\s+)?([A-Za-z0-9_*\s]+?)\s+(wgpu[A-Z]\w*)\s*\(([^)]*)\)\s*;" source
        |> Seq.filter (fun m -> not ((normalize (group 1 m)).StartsWith("typedef")))
        |> Seq.distinctBy (group 2)
        |> Seq.toArray

    section (
        "Native C Exports ("
        + string functions.Length
        + " functions)"
    )

    for m in functions do
        let ret = normalize (group 1 m)

        let args =
            parameters (group 3 m)
            |> Array.map (fun (n, t) -> resolve t + " " + safe n)
            |> String.concat ", "

        let ret = if ret = "void" then ret else resolve ret
        add "    [<DllImport(WgpuDllName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)>]"

        add (
            "    extern "
            + ret
            + " "
            + group 2 m
            + "("
            + args
            + ")"
        )

    add ""
    File.WriteAllText (path "src/Ranvier.Wgpu/Generated/WgpuBindings.fs", String.concat "\n" lines)
