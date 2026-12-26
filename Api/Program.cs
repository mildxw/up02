using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
using System.Collections.Concurrent;

var app=WebApplication.CreateBuilder(args).Build();
using(var db=new Store()) db.Init();
var sessions=new ConcurrentDictionary<string,(long id,bool admin,DateTime expires)>();
(long id,bool admin) Who(HttpRequest request)
{
    var key=request.Headers.Authorization.ToString();
    if(sessions.TryGetValue(key,out var s) && s.expires>DateTime.UtcNow) return (s.id,s.admin);
    return (0,false);
}
app.MapGet("/market",(HttpRequest req)=>{
    var (u,a)=Who(req);
    using var db=new Store();
    return db.Snapshot(u,a);
});
app.MapPost("/{action}", IResult (string action, Input x,HttpRequest req)=>{
    using var db=new Store();
    var (u,a)=Who(req);
    bool pending=false;
    try {
        var name=(x.Name??"").Trim();
        if(action is "login" or "register"){
            if(name.Length<2 || name.Length>40 || string.IsNullOrEmpty(x.Password))
                return Results.BadRequest("Введите логин от 2 до 40 символов и пароль.");
            if(action=="register"){
                if(x.Password!=x.Repeat || x.Password.Length<6)
                    return Results.BadRequest("Пароли должны совпадать и содержать от 6 символов.");
                db.Run("INSERT INTO Users(login,hash) VALUES(@p0,@p1)",name,Store.Hash(x.Password));
            }
            var row=db.Rows("SELECT * FROM Users WHERE login=@p0",name).FirstOrDefault();
            if(row==null || !Valid(x.Password,(string)row["hash"])) return Results.BadRequest("Неверный логин или пароль.");
            var token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var admin=(long)row["admin"]==1;
            sessions["Bearer "+token]=((long)row["id"],admin,DateTime.UtcNow.AddHours(8));
            return Results.Ok(new {token,admin});
        }
        if(u==0) return Results.Unauthorized();
        db.Run("BEGIN IMMEDIATE");
        pending=true;
        switch(action){
            case "logout": sessions.TryRemove(req.Headers.Authorization.ToString(),out _); break;
            case "favorite":
                db.Run(x.Active?"INSERT OR IGNORE INTO Favorites VALUES(@p0,@p1)":"DELETE FROM Favorites WHERE user=@p0 AND product=@p1",u,x.Id); break;
            case "cart": case "move":
                if(x.Qty==0 && action=="cart") db.Run("DELETE FROM Cart WHERE user=@p0 AND product=@p1",u,x.Id);
                else {
                    Require(x.Qty>0 && db.Rows("SELECT id FROM Products WHERE active=1 AND id=@p0 AND stock>=@p1",x.Id,x.Qty).Count>0,"Недостаточно товара или продажи приостановлены.");
                    db.Run("INSERT OR REPLACE INTO Cart VALUES(@p0,@p1,@p2)",u,x.Id,x.Qty);
                    if(action=="move") db.Run("DELETE FROM Favorites WHERE user=@p0 AND product=@p1",u,x.Id);
                }
                break;
            case "review":
                Require(x.Rating is >=1 and <=5 && name.Length is >0 and <=1000,"Введите текст отзыва до 1000 символов и оценку 1–5.");
                db.Run("INSERT INTO Reviews(user,product,rating,body) VALUES(@p0,@p1,@p2,@p3) ON CONFLICT(user,product) DO UPDATE SET rating=excluded.rating,body=excluded.body",u,x.Id,x.Rating,name);break;
            case "checkout": Checkout(db,u,x);break;
            case "moderate" when a: db.Run("DELETE FROM Reviews WHERE id=@p0",x.Id);break;
            case "status" when a:
                Require(new[]{"Оформлен","В обработке","Передан в доставку","Готов к выдаче","Получен","Отменён"}.Contains(name),"Неизвестный статус.");
                Require(db.Run("UPDATE Orders SET status=@p0 WHERE id=@p1 AND status NOT IN ('Получен','Отменён')",name,x.Id)==1,"Заказ уже закрыт.");
                if(name=="Отменён") db.Run("UPDATE Products SET stock=stock+(SELECT qty FROM Lines WHERE sale=@p0 AND product=Products.id) WHERE id IN (SELECT product FROM Lines WHERE sale=@p0)",x.Id);
                break;
            case "point" when a: case "category" when a:
                Require(name.Length>0,"Заполните название или адрес.");
                if(action=="point") db.Run(x.Id==0?"INSERT INTO Points(name,active) VALUES(@p0,@p1)":"UPDATE Points SET name=@p0,active=@p1 WHERE id=@p2",name,x.Active,x.Id);
                else db.Run(x.Id==0?"INSERT INTO Categories(name) VALUES(@p0)":"UPDATE Categories SET name=@p0 WHERE id=@p1",name,x.Id);
                break;
            case "product" when a:
                Require(name!="" && !string.IsNullOrWhiteSpace(x.Description) && x.Price>0 && x.Stock>=0 && x.Pack>0 && !string.IsNullOrEmpty(x.Image) && Path.GetFileName(x.Image)==x.Image,"Проверьте поля товара.");
                db.Run(x.Id==0?"INSERT INTO Products(name,description,image,category,price,stock,pack,active) VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7)":
                    "UPDATE Products SET name=@p0,description=@p1,image=@p2,category=@p3,price=@p4,stock=@p5,pack=@p6,active=@p7 WHERE id=@p8",
                    name,x.Description,x.Image,x.Category,x.Price,x.Stock,x.Pack,x.Active,x.Id);
                break;
            default: return Results.StatusCode(403);
        }
        db.Run("COMMIT");
        pending=false;
        return Results.Ok(new {ok=true});
    } catch(ArgumentException ex){return Results.BadRequest(ex.Message);}
      catch(SqliteException ex) when(ex.SqliteErrorCode==19){return Results.BadRequest("Запись уже существует или указаны неверные данные.");}
    finally {if(pending) db.Run("ROLLBACK");}
});
#if LOCAL_TEST
await EndpointTest.Run(app);
#else
app.Run("http://127.0.0.1:5184");
#endif

static bool Valid(string password,string hash){
    var calc=Store.Hash(password,Convert.FromBase64String(hash.Split('.')[0]));
    return CryptographicOperations.FixedTimeEquals(System.Text.Encoding.UTF8.GetBytes(calc),System.Text.Encoding.UTF8.GetBytes(hash));
}
static void Require(bool ok,string error){if(!ok) throw new ArgumentException(error);}

static void Checkout(Store db,long user,Input x)
{
    var items=x.Id==0 ? db.Rows("SELECT p.*,c.qty FROM Products p JOIN Cart c ON c.product=p.id WHERE c.user=@p0",user)
        :db.Rows("SELECT *,1 AS qty FROM Products WHERE id=@p0",x.Id);
    Require(items.Count>0,"Нет товаров для заказа.");
    long sum=items.Sum(i=>(long)i["price"]*(long)i["qty"]);
    Require(sum==x.Total,"Сумма изменилась. Обновите каталог.");
    var destination=(x.Name??"").Trim();
    if(x.Point==0) Require(sum>60000 && destination!="","Для доставки нужны адрес и сумма свыше 600 ₽.");
    else {
        var point=db.Rows("SELECT name FROM Points WHERE id=@p0 AND active=1",x.Point).FirstOrDefault();
        Require(point!=null,"Выберите действующий ПВЗ.");
        destination=(string)point["name"];
    }
    db.Run("INSERT INTO Orders(user,status,point,destination,total) VALUES(@p0,'Оформлен',@p1,@p2,@p3)",user,x.Point==0?null:x.Point,destination,sum);
    var order=db.Rows("SELECT last_insert_rowid() id")[0]["id"];
    foreach(var i in items){
        Require(db.Run("UPDATE Products SET stock=stock-@p0 WHERE id=@p1 AND active=1 AND stock>=@p0",i["qty"],i["id"])==1,"Недостаточно товара на складе или продажа остановлена.");
        db.Run("INSERT INTO Lines VALUES(@p0,@p1,@p2,@p3,@p4)",order,i["id"],i["name"],i["qty"],i["price"]);
    }
    if(x.Id==0) db.Run("DELETE FROM Cart WHERE user=@p0",user);
}

record Input(int Id=0,string Name="",string Password="",string Repeat="",int Qty=0,int Rating=0,
    int Point=0,long Total=0,string Description="",string Image="",int Category=0,int Price=0,
    int Stock=0,int Pack=1,bool Active=true);


