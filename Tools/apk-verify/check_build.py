"""Private Unity test artifact retrieval/verification; never publishes or enables a feed."""
import argparse,base64,concurrent.futures,hashlib,json,os,re,subprocess,sys,tempfile,urllib.parse,urllib.request,zipfile
from pathlib import Path
from loguru import logger
logger.remove()
from androguard.core.apk import APK
ROOT=Path(__file__).resolve().parent
PROJECT=os.environ.get('AMIRI_UNITY_PROJECT','')
PACKAGE='com.amiri.offroadnative'
SIGNER='dad9baaca1d13059f86d28836c4150fec5d69f0e4c74b9ae92fe6a2811053d95'
def retrieve(share,path,build,commit):
 if share.startswith('https://'):
  u=urllib.parse.urlparse(share);assert u.hostname=='cloud.unity.com' and u.path=='/public-share/build-automation/share'
  share=urllib.parse.parse_qs(u.query)['shareId'][0]
 assert re.fullmatch(r'[A-Za-z0-9_-]{20,128}',share)
 with urllib.request.urlopen('https://build-automation.services.api.unity.com/v2/shares/'+share,timeout=35) as f:meta=json.load(f)
 assert PROJECT and meta.get('projectGuid')==PROJECT and meta.get('platform')=='android' and meta.get('buildStatus') in ('success','successful','succeeded')
 assert meta.get('build')==build and meta.get('lastBuiltRevision','')==commit
 item=next(x for a in meta['links']['artifacts'] for x in a['files'] if x['filename'].lower().endswith('.apk'))
 href=item['href'];host=urllib.parse.urlparse(href).hostname or '';assert href.startswith('https://') and (host.endswith('.plasticscm.com') or host.endswith('.unity.com'))
 size=int(item['size']);assert 0<size<=300_000_000
 path.parent.mkdir(parents=True,exist_ok=True)
 with tempfile.TemporaryDirectory(dir=path.parent) as tmp:
  tmp=Path(tmp);block=3_500_000;ranges=[(i,lo,min(size-1,lo+block-1)) for i,lo in enumerate(range(0,size,block))]
  def fetch(spec):
   i,lo,hi=spec;p=tmp/str(i)
   for attempt in range(4):
    res=subprocess.run(['curl','-fsSL','--max-time','80','-r',f'{lo}-{hi}','-o',str(p),'-w','%{http_code}',href],capture_output=True,text=True)
    if res.returncode==0 and res.stdout=='206' and p.stat().st_size==hi-lo+1:return p
    if res.returncode==0 and len(ranges)==1 and res.stdout=='200' and p.stat().st_size==size:return p
   raise RuntimeError(f'Artifact range {i} failed')
  with concurrent.futures.ThreadPoolExecutor(max_workers=8) as pool:parts=list(pool.map(fetch,ranges))
  pending=path.with_suffix('.partial')
  try:
   with pending.open('wb') as out:
    for p in parts:out.write(p.read_bytes())
   assert pending.stat().st_size==size and base64.b64encode(hashlib.md5(pending.read_bytes()).digest()).decode()==item['md5sum']
   pending.replace(path)
  finally:
   if pending.exists():pending.unlink()
 return {'build':meta['build'],'revision':meta['lastBuiltRevision'],'branch':meta.get('scmBranch'),'unity':meta.get('unityVersion')}
def inspect(path):
 with zipfile.ZipFile(path) as z:
  assert z.testzip() is None and len(z.namelist())==len(set(z.namelist()))
  assert {'AndroidManifest.xml','resources.arsc','lib/arm64-v8a/libunity.so','lib/arm64-v8a/libil2cpp.so'}<=set(z.namelist())
 result=subprocess.run(['java','--class-path',str(ROOT/'apksig.jar'),str(ROOT/'VerifyFingerprint.java'),str(path)],check=True,capture_output=True,text=True)
 certs=re.findall(r'^sha256=([0-9a-f]{64})$',result.stdout,re.M);assert certs==[SIGNER],'Unexpected APK signing certificate'
 a=APK(str(path));assert a.get_package()==PACKAGE
 return {'package':a.get_package(),'versionCode':int(a.get_androidversion_code()),'versionName':a.get_androidversion_name(),'targetSdk':int(a.get_target_sdk_version()),'minSdk':int(a.get_min_sdk_version()),'signerSha256':certs[0],'sizeBytes':path.stat().st_size,'sha256':hashlib.sha256(path.read_bytes()).hexdigest(),'installPermission':'android.permission.REQUEST_INSTALL_PACKAGES' in a.get_permissions(),'nativeAbi':'arm64-v8a','verified':True}
def main():
 p=argparse.ArgumentParser();p.add_argument('apk',type=Path);p.add_argument('--fetch',action='store_true');p.add_argument('--build',type=int,required=True);p.add_argument('--commit');p.add_argument('--baseline',type=Path);p.add_argument('--target',type=int,default=35);p.add_argument('--min-version',type=int,default=0);p.add_argument('--require-updater',action='store_true');v=p.parse_args()
 meta=retrieve(sys.stdin.readline().strip(),v.apk,v.build,v.commit) if v.fetch else {}
 a=inspect(v.apk);assert a['versionCode']==v.build and a['versionCode']>v.min_version and a['targetSdk']==v.target
 if v.require_updater:assert a['installPermission']
 if v.baseline:
  b=inspect(v.baseline);assert b['signerSha256']==a['signerSha256'] and b['versionCode']<a['versionCode'];a['signerMatchesBaseline']=True
 print(json.dumps({**meta,**a},indent=2))
if __name__=='__main__':main()
