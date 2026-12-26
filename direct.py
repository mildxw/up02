import base64
exec(open("tests.py",encoding="utf-8-sig").read().split("with tempfile.TemporaryDirectory")[0])
def request(path="market",token="",status=200,**data):
    server.stdin.write(json.dumps(dict(action=path,token=token,body=data))+"\n")
    server.stdin.flush()
    while True:
        line=server.stdout.readline()
        if not line: raise Exception('server stopped')
        if line.startswith("RESULT "):break
        print(line)
    _,code,value=line.rstrip("\n").split(' ',2)
    obj=json.loads(base64.b64decode(value)) if value else None
    assert int(code)==status,(path,code,status,obj)
    return obj
with tempfile.TemporaryDirectory() as tmp:
    server=subprocess.Popen([root/'Api/bin/Debug/net8.0/Api.exe'],cwd=tmp,env=test_env,stdin=-1,stdout=-1,text=True,encoding='utf8')
    try:
        test()
        for name in ['student','admin','guest']:
            token=request('login',name=name,password=admin_password if name=='admin' else student_password)['token'] if name!='guest' else ''
            (root.parent/(name+'.json')).write_text(json.dumps(request(token=token)),encoding='utf8')
    finally:
        server.stdin.close()
        server.wait()
