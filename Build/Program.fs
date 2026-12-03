module Ranvier.Wgpu.Build.Program

open System
open System.IO
open System.Runtime.InteropServices
open System.Threading.Tasks
open Ranvier.Build
open Ranvier.Build.Recipes
open Ranvier.Build.Tui

let solution = "Ranvier.Wgpu.sln"

let rec findRoot (dir: DirectoryInfo) =
    if isNull dir then
        invalidOp ("Cannot locate " + solution)
    elif File.Exists (Path.Combine (dir.FullName, solution)) then
        dir.FullName
    else
        findRoot dir.Parent

let root = findRoot (DirectoryInfo AppContext.BaseDirectory)

let rid =
    Opt.string "--rid"
    |> Opt.def RuntimeInformation.RuntimeIdentifier

let tools = Dotnet.Stages.restoreToolsIsolated root

let formatConfig: Dotnet.FantomasConfig =
    {
        Root = root
        BatchMaxChars = Dotnet.DefaultBatchMaxChars
        Paths =
            [
                "Build"
                "src/Fable.Ranvier.Wgpu"
                "tests/Shared"
                "tests/Fable.Ranvier.Wgpu.Golden/Program.fs"
                "tests/Fable.Ranvier.Wgpu.Tests/PackingChecks.fs"
                "tests/Fable.Ranvier.Wgpu.Tests/BrowserChecks.fs"
                "samples/FableRanvierWgpuWaves/App.fs"
                "src/Ranvier.Wgpu.Sdl/WgpuSdlSurface.fs"
                "tests/Ranvier.Wgpu.Tests/Program.fs"
                for name in
                    [
                        "Native"
                        "Types"
                        "Primitives"
                        "Shaders"
                        "Batches"
                        "ScenePass"
                        "WgpuContext"
                    ] do
                    "src/Ranvier.Wgpu/" + name + ".fs"
            ]
    }

let build = stage "build solution" { cmd $"dotnet build {solution} -c Release" }

let generate =
    stage "generate WebGPU bindings" {
        Proc.ofTask (fun _ ->
            Bindings.generate root
            Task.FromResult ())
    }

let fetch selected force =
    Proc.ofTask (Runtimes.fetch root selected force)

let native =
    stage "qualify native runtime" {
        let! runtime = rid
        fetch [ runtime ] false
        build

        let args =
            [
                "run"
                "--project"
                "tests/Ranvier.Wgpu.Tests"
                "-c"
                "Release"
                "--no-build"
            ]

        if runtime.StartsWith ("linux-") then
            Cmd.exec "xvfb-run" ("-a" :: "dotnet" :: args)
            |> Cmd.env "SDL_VIDEODRIVER" "x11"
        else
            Cmd.exec "dotnet" args
    }

let browser =
    let npm args =
        if OperatingSystem.IsWindows () then
            Cmd.exec "cmd.exe" ([ "/d"; "/c"; "npm.cmd" ] @ args)
        else
            Cmd.exec "npm" args

    stage "qualify browser package" {
        fetch [ "win-x64" ] false
        tools

        stage "compile and compare browser render" {
            workdir "tests/Fable.Ranvier.Wgpu.Tests"
            npm [ "ci" ]
            npm [ "run"; "compile" ]
            npm [ "test" ]
            npm [ "run"; "golden" ]
            npm [ "run"; "test:browser" ]
        }
    }

let pack =
    stage "pack and verify" {
        fetch [] false

        for project, trace in
            [
                "Ranvier.Wgpu", false
                "Ranvier.Wgpu.Sdl", false
                "Ranvier.Wgpu.Sdl", true
                "Fable.Ranvier.Wgpu", false
            ] do
            Cmd.exec
                "dotnet"
                [
                    "pack"
                    "src/" + project + "/" + project + ".fsproj"
                    "-c"
                    "Release"
                    if trace then
                        "-p:RanvierTrace=true"
                    "-o"
                    "artifacts/nupkg"
                ]

        Packages.verify root
    }

let publish =
    stage "push validated packages" {
        let! key = Cohort.Opts.nugetApiKey
        and! dry = Cohort.Opts.dryPublish

        proc {
            if not dry then
                let packages =
                    Directory.GetFiles (Path.Combine (root, "bin"), "*.nupkg")
                    |> Array.sortBy (fun p ->
                        let name = Path.GetFileName (p)
                        let prefix = "Ranvier.Wgpu."

                        not (
                            name.StartsWith (prefix)
                            && Char.IsDigit (name[prefix.Length])
                        ),
                        name)

                if packages.Length = 0 then
                    failwith "Missing validated NuGet artifacts in bin/"

                let apiKey =
                    key
                    |> Option.defaultWith (fun () -> failwith "Set NUGET_API_KEY or --nuget-key.")

                for path in packages do
                    do!
                        Proc.run (
                            Cmd.exec
                                "dotnet"
                                [
                                    "nuget"
                                    "push"
                                    path
                                    "--source"
                                    "https://api.nuget.org/v3/index.json"
                                    "--skip-duplicate"
                                ]
                            |> Cmd.secretOpt "--api-key" (Some apiKey)
                        )
        }
    }

[<EntryPoint>]
let main argv =
    runCli argv {
        cliName "build"
        description "Build and qualify Ranvier.Wgpu"
        workdir root
        tui
        command "tools" { tools }
        command "bindings" { generate }

        command "check-bindings" {
            generate
            stage "compare generated source" { Cmd.exec "git" [ "diff"; "--exit-code"; "src/Ranvier.Wgpu/Generated/WgpuBindings.fs" ] }
        }

        command "fetch" {
            stage "fetch verified runtime archives" {
                let! rids = Opt.strings "--rid"
                and! force = Opt.flag "--force"
                fetch rids force
            }
        }

        command "build" { build }
        command "test" { native }
        command "browser" { browser }

        command "format" {
            tools
            Dotnet.Stages.fantomas formatConfig
        }

        command "pack" {
            tools
            pack
        }

        command "ci" {
            tools
            Dotnet.Stages.fantomasCheck formatConfig
            generate
            stage "check generated bindings" { Cmd.exec "git" [ "diff"; "--exit-code"; "src/Ranvier.Wgpu/Generated/WgpuBindings.fs" ] }
            native

            stage "windows browser qualification" {
                when' (OperatingSystem.IsWindows ())
                browser
            }

            pack
        }

        command "publish" { publish }
        ShipIt.Commands.shipit root
    }
