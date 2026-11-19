"""Explicit bounded full-run executions; independent from legacy 120s batches."""
from pathlib import Path
from lab_fs import ensure_clean_build_dir
import datetime as dt,hashlib,json,re,shutil,subprocess,sys,time
LAB=Path(__file__).resolve().parents[2]
if len(sys.argv)<4 or sys.argv[1]!='--batch' or not re.fullmatch(r'solver-[a-z0-9-]+',sys.argv[2]):raise RuntimeError('Explicit batch required')
batch=sys.argv[2];args=sys.argv[3:];work=LAB/'.build/runs'/(batch+'-work01');ledger=work/'ledger.json'
def utc():return dt.datetime.now(dt.timezone.utc)
def read(p):return json.loads(p.read_text(encoding='utf-8-sig'))
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest().upper()
def size():
 roots=[work,LAB/'.build/pinned-inputs/combatsolver-0.50.1-ending-powers02']+list((LAB/'.build/native-build').glob(batch+'-*'))+list((LAB/'.build/runs').glob(batch+'-exec-*'))
 return sum(p.stat().st_size for root in set(roots) for p in root.rglob('*') if p.is_file())
def save(d):ledger.write_text(json.dumps(d,indent=2),encoding='utf-8')
if args[0]=='register':
 work.mkdir(parents=True,exist_ok=True)
 plan=read(work/'plan.json')
 start=utc();save(dict(start=start.isoformat(),deadline=(start+dt.timedelta(minutes=30)).isoformat(),cap=plan.get('nativeCap',3),byteCap=plan.get('byteCap',2147483648),processSeconds=plan.get('processSeconds',480),entries=[]));sys.exit(0)
d=read(ledger)
if d.get('closedUtc') or len(d['entries'])>=d['cap'] or utc()>=dt.datetime.fromisoformat(d['deadline']) or size()>=d['byteCap']:raise RuntimeError('Full-run batch stop reached')
manifest=Path(args[0]).resolve();name=args[1];scenario=args[2];replay=args[3];plan=args[4];out=ensure_clean_build_dir(LAB/'.build/runs'/(batch+'-exec-'+name),LAB)
tool_paths=[Path(__file__),LAB/'tools/native-run/run-native-slice.ps1',LAB/'tools/native-run/NativeProcessBudget.ps1'];tools={str(p):sha(p) for p in tool_paths}
entry=dict(name=name,start=utc().isoformat(),manifest=str(manifest),output=str(out),scenario=scenario,replay=replay,solverPlan=str(Path(plan).resolve()),solverPlanSha256=sha(Path(plan)),tools=tools);d['entries'].append(entry);save(d)
cmd=['pwsh','-NoProfile','-File',str(LAB/'tools/native-run/run-native-slice.ps1'),'-BuildManifest',str(manifest),'-OutputDirectory',str(out),'-Scenario',scenario,'-Seed','LAB_V0111_NATIVE_DEV_01','-ProcessTimeoutSeconds','480','-ReplayPath',replay,'-SolverPlan',plan]
with (work/(name+'-wrapper.log')).open('w',encoding='utf-8') as log:
 child=subprocess.Popen(cmd,stdout=log,stderr=subprocess.STDOUT);entry['wrapperPid']=child.pid;save(d);began=time.monotonic()
 while child.poll() is None:
  if utc()>=dt.datetime.fromisoformat(d['deadline']) or size()>=d['byteCap'] or time.monotonic()-began>495:
   subprocess.run(['pwsh','-NoProfile','-Command',f'[System.Diagnostics.Process]::GetProcessById({child.pid}).Kill($true)'],check=True);entry['stoppedByBatchGate']=True;break
  time.sleep(.5)
 child.wait()
entry.update(ended=utc().isoformat(),wrapperExit=child.returncode,bytesAfter=size());save(d)
print(json.dumps(entry));sys.exit(child.returncode)
