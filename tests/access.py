import json
from urllib.request import Request, urlopen
from urllib.error import HTTPError
from pathlib import Path

env=dict(line.split("=",1) for line in Path(".env").read_text().splitlines() if "=" in line)
for name in ["admin","operator","viewer"]:
    data=json.dumps(dict(username=name,password=env[name.upper()+"_PASSWORD"])).encode()
    req=Request("http://localhost:5173/api/v1/auth/login",data,{"Content-Type":"application/json"})
    with urlopen(req,timeout=10) as resp:
        assert resp.status==200
        account=json.load(resp)
        assert account["username"]==name
        print(name,account["role"],resp.status)
