"""Run after dotnet build, with port 5184 free. Uses a temporary database."""
import os, secrets
admin_password = secrets.token_urlsafe(24)
student_password = secrets.token_urlsafe(18)
test_env = dict(os.environ, GMWOG_ADMIN_PASSWORD=admin_password)
import json, pathlib, subprocess, tempfile, time, urllib.request, urllib.error, sys
root=pathlib.Path(__file__).resolve().parent
url='http://127.0.0.1:5184/'
def request(path='market', token='', status=200, **data):
    payload=None if path=='market' else json.dumps(data).encode()
    req=urllib.request.Request(url+path,payload,{'Content-Type':'application/json','Authorization':'Bearer '+token})
    try:
        with urllib.request.urlopen(req, timeout=5) as response:
            result=json.load(response)
        assert status==200,(path,status,result)
        return result
    except urllib.error.HTTPError as e:
        assert e.code==status,(path,e.code,e.read())
def test():
    assert len(request()['products'])==4
    request('cart',status=401,id=1,qty=1)
    request('register',status=400,name='student',password=student_password,repeat=student_password[:-1])
    token=request('register',name='student',password=student_password,repeat=student_password)['token']
    def user(path='market',**kw):return request(path,token,**kw)
    request('register',status=400,name='student',password=student_password,repeat=student_password)
    user('product',status=403)
    print('OK guest, signup, repeat password, duplicate, access control')
    admin=request('login',name='admin',password=admin_password)['token']
    def edit(price=45000,active=True):
        request('product',admin,id=1,name='Кружка «Сирень»',description='Керамика, 330 мл.',category=1,price=price,stock=12,active=active,image='cup.png')
    user('favorite',id=1,active=True)
    user('move',id=1,qty=1)
    assert user()['products'][0]['fav']==0
    user('cart',id=3,qty=1)
    user('cart',id=1,qty=13,status=400)
    user('checkout',id=1,total=45000,name='Москва',status=400)
    user('checkout',total=60000,name='Москва',status=400)
    user('checkout',total=60000,point=99,status=400)
    user('checkout',total=59999,point=1,status=400)
    user('checkout',total=60000,point=1)
    assert user()['products'][0]['stock']==11
    print('OK favorites, stock cap, pickup, threshold 450 / 600')
    edit(50000)
    assert user()['lines'][0]['price']==45000
    user('cart',id=1,qty=1)
    user('cart',id=2,qty=1)
    user('checkout',id=4,total=129000,status=400)
    user('checkout',id=4,total=129000,name='Москва, ул. Примерная, 3')
    assert user()['products'][0]['qty']==1
    assert request()['orders']==[]
    other=request('register',name='reader',password=student_password,repeat=student_password)['token']
    assert request('market',other)['orders']==[]
    print('OK historical price, direct purchase, address, private history')
    request('product',admin,id=2,name='Блокнот «Мята»',description='А5',category=2,price=30000,stock=0,image='book.png')
    user('checkout',total=80000,point=1,status=400)
    assert user()['products'][0]['stock']==12 and len(user()['orders'])==2 and user()['products'][1]['qty']==1
    request('product',admin,id=2,name='Блокнот «Мята»',description='А5',category=2,price=30000,stock=8,image='book.png')
    edit(active=False)
    user('checkout',id=1,total=45000,point=1,status=400)
    edit()
    request('status',admin,id=2,name='Отменён')
    request('status',admin,id=2,name='Отменён',status=400)
    assert user()['products'][3]['stock']==4
    print('OK rollback, disabled sales, cancellation and restocking once')
    user('review',id=1,rating=5,name='Удобная ручка, кружка хорошо держит тепло.')
    request('review',other,id=1,rating=3,name='Оценка')
    assert request()['products'][0]['rating']==4
    request('moderate',admin,id=2)
    assert request()['products'][0]['rating']==5
    request('category',admin,name='Декор')
    request('point',admin,name='Москва, ул. Тестовая, 1')
    request('point',admin,id=3,name='Москва, ул. Тестовая, 1',active=False)
    assert len(request()['points'])==2 and len(request()['categories'])==4
    print('OK public rating, moderation, categories, pickup deactivation')
    user('review',id=1,rating=0,name='Ошибка',status=400)
    user('review',id=1,rating=4,name='Новый текст')
    assert len(user()['reviews'])==1 and user()['products'][0]['rating']==4
    user('favorite',id=4,active=True)
    user('favorite',id=4,active=False)
    assert user()['products'][3]['fav']==0
    user('cart',id=1,qty=2)
    user('cart',id=2,qty=0)
    assert user()['products'][0]['qty']==2 and user()['products'][1]['qty']==0
    user('checkout',total=90000,point=3,status=400)
    user('checkout',total=90000,point=2)
    assert user()['orders'][0]['total']==90000 and user()['products'][0]['qty']==0
    user('logout')
    user('cart',id=1,qty=1,status=401)
    print('OK review update, favorites removal, cart edit, pickup over 600, logout')
with tempfile.TemporaryDirectory() as tmp:
    server=subprocess.Popen([root/'Api/bin/Debug/net8.0/Api.exe'],cwd=tmp,env=test_env,stdout=subprocess.DEVNULL)
    try:
        for _ in range(60):
            time.sleep(.2)
            if server.poll()!=None:raise RuntimeError('Server stopped')
            if not (pathlib.Path(tmp)/'market.db').exists():continue
            try:request();break
            except OSError:pass
        else:raise RuntimeError('API unavailable')
        test()

    finally:
        server.terminate()
        server.wait()

