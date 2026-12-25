from pathlib import Path
import tempfile, subprocess, json, sys
base=Path(__file__).resolve().parents[1]
u=Path(sys.argv[1]) if len(sys.argv)>1 else Path("C:/Program Files/Unity/Hub/Editor/2022.3.43f1/Editor/Data")
runtime=u/"NetCoreRuntime"
dotnet=runtime/"dotnet.exe"
sdk=u/"DotNetSdkRoslyn/csc.dll"
lib=next((runtime/"shared/Microsoft.NETCore.App").glob("6.*"))
with tempfile.TemporaryDirectory() as temp:
    file=Path(temp)/"Smoke.dll"
    sources=["tests/Smoke.cs","Client/Plugin.cs","Client/Settings.cs","Client/Rhythm.cs","Client/Motion.cs","Client/Responses.cs","Client/Footing.cs","Client/Mechanics.cs","Client/Release.cs","Client/Landing.cs","Client/LiveGait.cs"]
    subprocess.run([dotnet,sdk,"/noconfig","/nostdlib+","/langversion:latest","/nologo","/warnaserror+","/out:"+str(file)]
                   +["/r:"+str(p) for p in lib.glob("*.dll") if p.name in ("System.Private.CoreLib.dll","System.Runtime.dll","System.Collections.dll","System.Console.dll","System.Numerics.Vectors.dll","System.Runtime.Numerics.dll","System.ComponentModel.Primitives.dll","System.ComponentModel.TypeConverter.dll")]
                   +sources,cwd=base,check=True)
    file.with_suffix(".runtimeconfig.json").write_text(json.dumps({"runtimeOptions":{"tfm":"net6.0","framework":{"name":"Microsoft.NETCore.App","version":lib.name}}}))
    subprocess.run([dotnet,file],check=True)
