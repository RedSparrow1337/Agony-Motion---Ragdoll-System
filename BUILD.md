# Agony Motion 1.0.0 · Build and test

Use Python 3, SPT 4.1.6 and Unity Editor 2022.3.43f1 on Windows. The commands below run in the source directory. The plugin build consumes references from a local SPT installation and creates `build\AgonyMotion.dll`. It does not install the plugin.

```powershell
$spt = 'D:\SPT'
$editor = 'C:\Program Files\Unity\Hub\Editor\2022.3.43f1\Editor\Data'
python build.py $spt $editor
python tests/test.py $editor
python tests/check_settings.py $spt $editor
python tests/compare.py
```

The smoke tests exercise the hooks and controller against stand-ins. The settings test loads BepInEx and ConfigurationManager from SPT and builds the real setting entries under Mono. It uses a temporary configuration directory. An optional third argument accepts the path to an existing configuration file to test a copy. The test does not display an in-game window.

## Physics comparison

The included CSV files contain measurements from an artificial 12-body rig. The measurements are specific to this build environment. The comparison covers the recorded fields at the exported precision. Game assets, terrain and camera visibility are outside its scope.

To regenerate the reference comparison, put the development source directory `AgonyMotion-2.4.4` beside this source directory. Without it only the release controller runs. Use a new directory for the Unity project.

```powershell
$rig = Join-Path (Get-Location) 'build\comparison'
python tests/riglab.py $rig
$unity = Join-Path $editor '..\Unity.exe'
$env:AGONY_RAID_ONLY = '0'
& $unity -batchmode -nographics -quit -projectPath $rig -executeMethod Lab.Run -logFile "$rig\Both.log" | Out-Null
python tests/measure.py "$rig\Both.log" tests/RigResults.csv
$env:AGONY_RAID_ONLY = '6'
& $unity -batchmode -nographics -quit -projectPath $rig -executeMethod Lab.Run -logFile "$rig\Solo.log" | Out-Null
python tests/measure.py "$rig\Solo.log" tests/RigSolo.csv
Remove-Item Env:AGONY_RAID_ONLY
python tests/compare.py
```

The first process runs 2.4.4 then 1.0.0. The second runs 1.0.0 alone. The comparison uses the first controller in each process so that physics scene initialization and scenario order match. Running both controllers back to back in one process produced small differences. Fresh starts on this machine matched across all 1,223 scenarios.
