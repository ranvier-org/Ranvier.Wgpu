# Repository commands

Use `./build.sh` from Bash or `.\build.cmd` from PowerShell and the Windows command prompt.
The launchers publish the native runner when its inputs change.

Run `./build.sh ci` for platform-local checks. Windows also runs the browser comparison.
Use `./build.sh fetch` to stage pinned runtimes, and `./build.sh bindings` to regenerate WebGPU
bindings after updating the headers or type map. The pack command checks native and Fickl consumers.
