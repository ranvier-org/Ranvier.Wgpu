module Ranvier.Wgpu.Build.Packages

open System
open System.IO
open System.IO.Compression
open System.Xml.Linq
open System.Text.Json
open Ranvier.Build

let private validate root feed =
    let packages = Directory.GetFiles (feed, "*.nupkg")

    if packages.Length <> 4 then
        failwith $"Expected four NuGet packages in {feed}"

    let package id =
        packages
        |> Array.find (fun p ->
            let file = Path.GetFileNameWithoutExtension (p)
            let prefix = id + "."

            file.StartsWith (prefix, StringComparison.Ordinal)
            && Char.IsDigit (file[prefix.Length]))

    let readEntries (zip: ZipArchive) paths =
        for p in paths do
            if isNull (zip.GetEntry p) then
                failwith $"Missing package entry {p}"

    use native = ZipFile.OpenRead (package "Ranvier.Wgpu")
    use pins = JsonDocument.Parse (File.ReadAllText (Path.Combine (root, "pins.json")))

    readEntries
        native
        [
            "README.md"
            "THIRD-PARTY-NOTICES.md"
            "ranvier-icon.png"
            for runtime in pins.RootElement.GetProperty("runtimes").EnumerateObject() do
                "runtimes/"
                + runtime.Name
                + "/native/"
                + runtime.Value.GetProperty("file").GetString()
        ]

    let fablePkg = package "Fable.Ranvier.Wgpu"
    use fable = ZipFile.OpenRead fablePkg

    readEntries
        fable
        [
            "fable/Fable.Ranvier.Wgpu.fsproj"
            "lib/net10.0/Fable.Ranvier.Wgpu.dll"
            "README.md"
            "ranvier-icon.png"
            for name in
                [
                    "Types"
                    "Primitives"
                    "Shaders"
                    "GlslShaders"
                    "WebGpu"
                    "WebGl2"
                    "Packing"
                    "Backend"
                    "WebGpuBackend"
                    "WebGl2Backend"
                    "Batches"
                    "ScenePass"
                    "WgpuContext"
                ] do
                "fable/" + name + ".fs"
        ]

    use stream = fable.GetEntry("fable/Fable.Ranvier.Wgpu.fsproj").Open()

    for item in XDocument.Load(stream).Descendants(XName.Get ("Compile")) do
        let path =
            match item.Element (XName.Get ("Link")) with
            | null -> item.Attribute(XName.Get ("Include")).Value
            | link -> link.Value

        readEntries
            fable
            [
                "fable/"
                + (if path.StartsWith ("./") then path.Substring (2) else path)
            ]

    Path.GetFileNameWithoutExtension(fablePkg).Substring("Fable.Ranvier.Wgpu.".Length)

let verify root =
    let feed = Path.Combine (root, "artifacts/nupkg")

    stage "verify packed layouts and consumers" {
        proc {
            let version = validate root feed
            let temp = Directory.CreateTempSubdirectory("wgpu-consumers-").FullName

            try
                for name in [ "Native"; "Browser" ] do
                    let dir = Path.Combine (temp, name)
                    Directory.CreateDirectory (dir) |> ignore
                    File.Copy (Path.Combine (root, "Build/Consumers", name + ".fs.txt"), Path.Combine (dir, "Program.fs"))

                    let id, v =
                        if name = "Native" then
                            "Ranvier.Wgpu.Sdl", "*-*"
                        else
                            "Fable.Ranvier.Wgpu", version

                    let project = Path.Combine (dir, "Consumer.fsproj")

                    File.WriteAllText (
                        project,
                        "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework></PropertyGroup><ItemGroup><Compile Include=\"Program.fs\"/><PackageReference Include=\""
                        + id
                        + "\" Version=\""
                        + v
                        + "\"/></ItemGroup></Project>"
                    )

                    let config =
                        "<configuration><packageSources><clear/><add key=\"local\" value=\""
                        + System.Security.SecurityElement.Escape (feed)
                        + "\"/><add key=\"nuget.org\" value=\"https://api.nuget.org/v3/index.json\"/></packageSources></configuration>"

                    File.WriteAllText (Path.Combine (dir, "NuGet.config"), config)

                    if name = "Native" then
                        do! Proc.run (Cmd.exec "dotnet" [ "build"; project; "-c"; "Release" ])
                    else
                        let output = Path.Combine (dir, "out")
                        File.WriteAllText (Path.Combine (dir, "package.json"), "{\"type\":\"module\"}")

                        do!
                            Proc.run (
                                Cmd.exec "dotnet" [ "fickl"; project; "--outDir"; output ]
                                |> Cmd.env "NUGET_PACKAGES" (Path.Combine (dir, "packages"))
                            )

                        let! line = Proc.text (Cmd.exec "node" [ Path.Combine (output, "Program.js") ])

                        if
                            line.Trim ()
                            <> "blue 0.914; glsl true; backend Auto"
                        then
                            failwith $"Unexpected consumer output: {line}"
            finally
                Directory.Delete (temp, true)
        }
    }
