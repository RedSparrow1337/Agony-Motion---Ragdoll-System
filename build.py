# Adapted from the local Ragdoll Kinetics build script for AgonyMotion.
from pathlib import Path
import tempfile,subprocess,re,sys
def compile_mod():
    root=Path(sys.argv[1]) if len(sys.argv)>1 else Path('D:/SPT')
    u=Path(sys.argv[2]) if len(sys.argv)>2 else Path('C:/Program Files/Unity/Hub/Editor/2022.3.43f1/Editor/Data')
    base=Path(__file__).resolve().parent
    project=(base/'Client/AgonyMotion.Client.csproj').read_text(encoding='utf-8-sig')
    version=re.search(r'<AssemblyVersion>(.*?)</AssemblyVersion>',project)[1]
    refs=[root/p.replace("$(SptRoot)\\","") for p in re.findall(r'<HintPath>(.*?)</HintPath>',project)]
    refs+=[root/'EscapeFromTarkov_Data/Managed'/n for n in ('mscorlib.dll','netstandard.dll','System.dll','System.Core.dll','System.Runtime.Serialization.dll')]
    sources=sorted(p for p in (base/'Client').rglob('*.cs') if not {'bin','obj'}.intersection(p.parts))
    out=base/'build'/'AgonyMotion.dll'
    out.parent.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory() as tmp:
        v=Path(tmp)/'Version.cs'
        v.write_text(f'[assembly:System.Reflection.AssemblyVersion("{version}")]\n[assembly:System.Reflection.AssemblyFileVersion("{version}")]\n[assembly:System.Reflection.AssemblyCompany("AgonyMotion contributors")]\n')
        cmd=[str(u/'NetCoreRuntime/dotnet.exe'),str(u/'DotNetSdkRoslyn/csc.dll'),'/noconfig','/nostdlib+','/target:library','/langversion:latest','/optimize+','/deterministic+','/nologo','/utf8output','/warnaserror+','/out:'+str(out)]+['/r:'+str(p) for p in refs]+[str(p) for p in sources]+[str(v)]
        subprocess.run(cmd,check=True)
    print(out,out.stat().st_size)
if __name__=='__main__':
    compile_mod()

