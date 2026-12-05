"""One disposable Windows qualification of the released app server and desktop sender."""
import hashlib
import json
import os
import pathlib
import shutil
import subprocess
import sys
import tempfile
import threading
import time
import uuid
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer


class Model(BaseHTTPRequestHandler):
    sequence = 0

    def log_message(self, *_):
        pass

    def do_POST(self):
        self.rfile.read(int(self.headers['content-length']))
        type(self).sequence += 1
        ident = str(type(self).sequence)
        msg = dict(type='message', id='msg_' + ident, role='assistant', status='completed',
                   content=[dict(type='output_text', text='Fixture received.', annotations=[])])
        reply = dict(id='resp_' + ident, object='response', status='completed', output=[msg],
                     usage=dict(input_tokens=2, output_tokens=1, total_tokens=3))
        events = [dict(type='response.created', response={**reply,'status':'in_progress','output':[]}),
                  dict(type='response.output_item.added', output_index=0,item={**msg,'status':'in_progress','content':[]}),
                  dict(type='response.output_item.done', output_index=0,item=msg),
                  dict(type='response.completed',response=reply)]
        self.send_response(200)
        self.send_header('Content-type','text/event-stream')
        self.end_headers()
        for n,event in enumerate(events):
            self.wfile.write(('event: '+event['type']+'\ndata: '+json.dumps({**event,'sequence_number':n})+'\n\n').encode())
        self.wfile.flush()


class Stdio:
    def __init__(self):
        self.proc = subprocess.Popen([exe,'--listen','stdio://',*model_config],stdin=subprocess.PIPE,stdout=subprocess.PIPE,
                                     stderr=diagnostics,text=True,encoding='utf-8',env=env,cwd=workspace)
        self.seq = 0
        self.completed = {}
        self.rpc('initialize',{'clientInfo': {'name':'disposable_windows_probe','version':'1'}})
        self.proc.stdin.write('{"method":"initialized"}\n')
        self.proc.stdin.flush()

    def rpc(self,method,params):
        self.seq += 1
        self.proc.stdin.write(json.dumps({'id':self.seq,'method':method,'params':params})+'\n')
        self.proc.stdin.flush()
        for line in self.proc.stdout:
            msg=json.loads(line)
            self.observe(msg)
            if 'method' not in msg and msg.get('id')==self.seq:
                if 'error' in msg: raise RuntimeError(msg['error'])
                return msg['result']
        raise RuntimeError('Fixture app server disconnected')

    def observe(self,msg):
        if msg.get('method')=='turn/completed':
            turn=msg['params']['turn'];self.completed[turn['id']]=turn

    def await_completion(self, turn):
        while turn not in self.completed:
            line=self.proc.stdout.readline()
            if not line:raise RuntimeError('Fixture app server disconnected before completion')
            self.observe(json.loads(line))
        state=self.completed[turn]
        if state['status']!='completed':raise RuntimeError(('Fixture turn',state['status'],state.get('error')))

    def close(self):
        self.proc.terminate()
        self.proc.wait(10)


def local(*args, expected=(0,)):
    proc=subprocess.run([cli,*args],env=env,capture_output=True,timeout=40,text=True,encoding='utf-8')
    if proc.returncode not in expected: raise RuntimeError((str(args[0]), proc.returncode, proc.stderr[-800:]))
    return json.loads(proc.stdout)


def scoped(*args):
    return local(*args,'--workspace',workspace,'--json')


def prepare_route(path):
    # Use the same published Windows state ACLs as the runtime and a long-form local path.
    project=wd/'setup';project.mkdir()
    (project/'setup.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0-windows</TargetFramework><OutputType>Exe</OutputType></PropertyGroup><ItemGroup><PackageReference Include="Monstertacle.Multisession.Windows" Version="0.2.0-alpha.10" /></ItemGroup></Project>',encoding='utf8')
    (project/'Program.cs').write_text('using Monstertacle.Multisession.Windows; using Monstertacle.Multisession.Contracts; await using var lease = WindowsStateDirectoryLease.CreateNew(args[0]); await lease.PrepareFileAsync("route.json", StateFileMode.CreateNew, default);',encoding='utf8')
    subprocess.run(['dotnet','run','--project',str(project/'setup.csproj'),'--',str(path)],check=True,timeout=60)


exe=sys.argv[1]
repository=pathlib.Path.cwd()
cli=str(repository/'src/Monstertacle.Local/bin/Release/net11.0-windows/monstertacle.exe')
peer=str(repository/'tests/AcpPeer/bin/Release/net11.0/AcpPeer.dll')
wd=pathlib.Path(tempfile.mkdtemp(prefix='mst-wd-',dir=os.environ['RUNNER_TEMP']))
workspace=wd/'work'; workspace.mkdir()
route=wd/'route'
profile=wd/'profile'; profile.mkdir()
sock=wd/'socket'/'e.sock'
assert len(str(sock).encode()) < 108
keys=('PATH','SYSTEMROOT','WINDIR','COMSPEC','PATHEXT','PROGRAMDATA','PROGRAMFILES','PROGRAMFILES(X86)','USERPROFILE','LOCALAPPDATA','APPDATA','TEMP','TMP','USERNAME','USERDOMAIN','HOMEDRIVE','HOMEPATH','DOTNET_ROOT','NUMBER_OF_PROCESSORS')
env={k:os.environ[k] for k in keys if k in os.environ}
env.update(CODEX_HOME=str(profile),MONSTERTACLE_STATE_HOME=str(wd/'source'),MONSTERTACLE_ACP_EXECUTABLE=shutil.which('dotnet'),MONSTERTACLE_ACP_ARGS=json.dumps([peer]))
model=ThreadingHTTPServer(('127.0.0.1',0),Model)
threading.Thread(target=model.serve_forever,daemon=True).start()
model_config=['-c','model="fixture"','-c','model_provider="fixture"','-c',f'model_providers.fixture={{name="Local",base_url="http://127.0.0.1:{model.server_port}/v1",wire_api="responses",requires_openai_auth=false}}']
prepare_route(route)
diagnostics=open(wd/'server.stderr','w',encoding='utf8')
server=None
seed=None
try:
    seed=Stdio()
    tid=seed.rpc('thread/start',{'cwd':str(workspace),'ephemeral':False,'approvalPolicy':'on-request'})['thread']['id']
    start=seed.rpc('turn/start',{'threadId':tid,'input':[{'type':'text','text':'Reply with the synthetic receipt.'}]})['turn']['id']
    seed.await_completion(start)
    print('Saved a synthetic model turn on the verified Windows app server',flush=True)
    seed.close();seed=None
    server=subprocess.Popen([exe,'--listen','unix://'+str(sock),*model_config],env=env,cwd=workspace,stdout=subprocess.DEVNULL,stderr=diagnostics)
    for _ in range(100):
        if server.poll() is not None: raise RuntimeError('Private listener exited')
        if sock.parent.exists(): break
        time.sleep(.1)
    time.sleep(.5)
    if server.poll() is not None: raise RuntimeError('Private socket process exited')
    print('Private Windows listener process running',flush=True)
    sub,ins,principal,request=(str(uuid.uuid4()) for _ in range(4))
    scoped('enroll',sub,ins,principal,tid)
    scoped('run','--id',request,'--subscription',sub,'Inspect this harmless fixture.')
    feed=scoped('events',sub,'--after','0')['feed']
    dest={k:feed[k] for k in ('installation','principal','subscription','workspace','conversation')}
    manifest=route/'route.json';manifest.write_text(json.dumps({'destination':dest,'socket':str(sock),'feed':{'executable':cli,'arguments':['mcp','--stdio','--workspace',str(workspace),'--subscription',sub]}}),encoding='utf8')
    assert local('desktop-init',route)['state']=='initialized'
    for _ in range(15):
        result=local('desktop-step',route,expected=(0,3))
        if result['state']=='accepted':break
        assert result['state']=='uncertain',result['state']
        time.sleep(.15)
    else: raise RuntimeError('Receipt remained uncertain')
    entry=result['receipt'];saved=entry['evidence'];packet=entry['packet']
    assert packet['event']==feed['events'][0] and packet['destination']==dest
    assert packet['event']['sha256']==hashlib.sha256(b'Reviewed work').hexdigest()
    assert local('desktop-step',route)['state']=='idle'
    server.terminate();server.wait(10);server=None
    seed=Stdio()
    turns=seed.rpc('thread/turns/list',{'threadId':tid,'limit':32,'itemsView':'full'})['data']
    items=[(t['id'],i['id']) for t in turns for i in t['items'] if i['type']=='functionCallOutput' and i['name']=='monstertacle_completion' and json.loads(i['output'])==packet]
    assert items==[(saved['turn'],saved['item'])]
    assert (workspace/'calls.txt').read_text().splitlines()==['called']
    print('PASS Windows x64, verified Codex app-server 0.174.0, private native Unix socket, real Local MCP event, one typed persisted event and one native fixture dispatch. No phone or desktop GUI in this test.',flush=True)
except BaseException:
    diagnostics.flush()
    print((wd/'server.stderr').read_text(encoding='utf8',errors='replace')[-2500:],flush=True)
    raise
finally:
    if seed:seed.close()
    if server:server.terminate();server.wait(10)
    scoped('host-stop');model.shutdown();diagnostics.close()
