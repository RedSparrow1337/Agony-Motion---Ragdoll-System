from pathlib import Path
import sys
# Optional Unity batch-mode comparison on an artificial body. No SPT assets.
p=Path(sys.argv[1]).resolve()
if not p.exists():
 p.mkdir(parents=True)
 for name in ('Assets','ProjectSettings','Packages'): (p/name).mkdir()
 (p/'ProjectSettings/ProjectVersion.txt').write_text('m_EditorVersion: 2022.3.43f1\n')
 (p/'Packages/manifest.json').write_text('{"dependencies":{"com.unity.modules.physics":"1.0.0"}}\n')
 (p/'agony-test-only').touch()
assert (p/'agony-test-only').is_file()
base=Path(__file__).resolve().parents[1]
a=p/'Assets'
for label,root in [('Baseline',base.parent/'AgonyMotion-2.4.4'),('Candidate',base)]:
 if not (root/'Client/Motion.cs').is_file(): continue
 for f in (root/'Client').glob('*.cs'):
  if f.name in ('Plugin.cs','LiveGait.cs','Settings.cs'): continue
  s=f.read_text(encoding="utf-8-sig").replace('namespace AgonyMotion','namespace '+label).replace('Time.time','LabClock.Now').replace('Time.fixedDeltaTime','LabClock.Step').replace('private void FixedUpdate()', 'internal void Tick()').replace('Destroy(this);','')
  (a/(label+f.name)).write_text(s,encoding='utf-8')
 s=(base/'tests/RigLab.cs').read_text(encoding='utf-8-sig').replace('namespace RigTest','namespace '+label)
 if label=='Candidate': s='#define CANDIDATE\n'+s
 (a/(label+'Lab.cs')).write_text(s,encoding='utf-8')
(a/'Lab.cs').write_text((base/'tests/RigWorld.cs').read_text(encoding='utf-8-sig'),encoding='utf-8')
print(p)
