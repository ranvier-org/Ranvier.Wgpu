module Ranvier.Wgpu.Build.Runtimes

open System
open System.IO
open System.IO.Compression
open System.Net.Http
open System.Security.Cryptography
open System.Text.Json
open System.Threading

let fetch root (rids: string list) force (ct: CancellationToken) =
    task {
        use document =
            JsonDocument.Parse (File.ReadAllText (Path.Combine (root, "pins.json")))

        let upstream = document.RootElement.GetProperty ("upstream")
        let tag = upstream.GetProperty("tag").GetString()
        let repository = upstream.GetProperty("repository").GetString().TrimEnd('/')
        let pins = document.RootElement.GetProperty ("runtimes")

        let selected =
            if rids.IsEmpty then
                [ for p in pins.EnumerateObject () -> p.Name ]
            else
                rids

        use client = new HttpClient (Timeout = TimeSpan.FromMinutes (2.))
        client.DefaultRequestHeaders.UserAgent.ParseAdd ("Ranvier.Wgpu-fetch/1.0")

        for rid in selected do
            let pin = pins.GetProperty (rid)

            let file (name: string) =
                pin.GetProperty(name).GetString()

            let directory = Path.Combine (root, "src/Ranvier.Wgpu/runtimes", rid, "native")
            let target = Path.Combine (directory, file "file")
            let stamp = Path.Combine (directory, ".pin-sha256")
            let expected = (file "archiveSha256").ToLowerInvariant()
            let stampText = tag + ":" + expected

            if
                force
                || not (
                    File.Exists (target)
                    && File.Exists (stamp)
                    && (File.ReadAllText stamp).Trim() = stampText
                )
            then
                let url =
                    repository
                    + "/releases/download/"
                    + tag
                    + "/"
                    + file "asset"

                Console.WriteLine ($"Downloading {url}")
                let! payload = client.GetByteArrayAsync (url, ct)
                let actual = Convert.ToHexStringLower (SHA256.HashData (payload))

                if actual <> expected then
                    failwith $"SHA-256 mismatch for {url}: expected {expected}, got {actual}"

                use bytes = new MemoryStream (payload)
                use archive = new ZipArchive (bytes, ZipArchiveMode.Read)
                let entry = archive.GetEntry (file "entry")

                if isNull entry then
                    failwith $"Missing pinned archive entry in {url}"

                Directory.CreateDirectory (directory) |> ignore
                let temporary = Path.Combine (directory, Path.GetRandomFileName ())

                try
                    entry.ExtractToFile temporary

                    if
                        not (OperatingSystem.IsWindows ())
                        && not (rid.StartsWith ("win-"))
                    then
                        let execute =
                            UnixFileMode.UserExecute
                            ||| UnixFileMode.GroupExecute
                            ||| UnixFileMode.OtherExecute

                        File.SetUnixFileMode (temporary, File.GetUnixFileMode (temporary) ||| execute)

                    use commit =
                        File.Open (Path.Combine (directory, ".pin-lock"), FileMode.OpenOrCreate, FileAccess.Write, FileShare.None)

                    File.Delete stamp
                    File.Move (temporary, target, true)
                    File.WriteAllText (stamp, stampText + "\n")
                finally
                    File.Delete temporary
    }
