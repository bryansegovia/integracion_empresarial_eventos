from http.client import RemoteDisconnected
import json,urllib.request as http,urllib.error as errors,time,os
config = os.environ.get("TEST_ENV", ".env")
env = dict(x.strip().split("=", 1) for x in open(config) if "=" in x) if os.path.exists(config) else os.environ
headers={'Content-Type':'application/json'}
def call(path,body=None):
 req=http.Request('http://127.0.0.1:'+os.environ.get('TEST_PORT','5181')+'/api/v1/'+path,None if body is None else json.dumps(body).encode(),headers)
 with http.urlopen(req,timeout=10) as res:return json.load(res)
for _ in range(40):
 try:session=call('auth/login',dict(username='admin',password=env['ADMIN_PASSWORD']));break
 except errors.HTTPError:raise
 except (errors.URLError,RemoteDisconnected):time.sleep(1)
headers['Authorization']='Bearer '+session['token']
