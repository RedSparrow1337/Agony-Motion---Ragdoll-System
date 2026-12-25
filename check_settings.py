from pathlib import Path
import tempfile,subprocess,os,shutil,sys
base=Path(__file__).resolve().parents[1]
spt=Path(sys.argv[1]) if len(sys.argv)>1 else Path('D:/SPT')
editor=Path(sys.argv[2]) if len(sys.argv)>2 else Path('C:/Program Files/Unity/Hub/Editor/2022.3.43f1/Editor/Data')
core=spt/'BepInEx/core'
game=spt/'EscapeFromTarkov_Data/Managed'
manager=spt/'BepInEx/plugins/spt/ConfigurationManager'
with tempfile.TemporaryDirectory() as tmp:
    path=Path(tmp)
    if len(sys.argv)>3:
        shutil.copyfile(sys.argv[3],path/'language-test.cfg')
    plugin=path/'AgonyMotion.dll'
    shutil.copyfile(base/'build'/plugin.name,plugin)
    refs=[game/f'{x}.dll' for x in ('mscorlib','netstandard','System','System.Core','UnityEngine','UnityEngine.CoreModule')]
    refs+=[core/'BepInEx.dll',plugin]
    subprocess.run([editor/'NetCoreRuntime/dotnet.exe',editor/'DotNetSdkRoslyn/csc.dll',
        '/nologo','/target:exe','/nostdlib+','/noconfig','/out:SettingsCheck.exe',
        *['/r:'+str(p) for p in refs],base/'tests/SettingsCheck.cs'],cwd=tmp,check=True)
    env=dict(os.environ,MONO_PATH=os.pathsep.join(map(str,[core,manager,game])))
    subprocess.run([editor/'MonoBleedingEdge/bin/mono.exe','SettingsCheck.exe',
        manager/'ConfigurationManager.dll','language-test.cfg'],cwd=tmp,env=env,check=True)