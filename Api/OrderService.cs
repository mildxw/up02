// Оформление вызывается внутри транзакции, открытой обработчиком API.
internal static class OrderService
{
    public static void Require(bool ok, string error) { if (!ok) throw new ArgumentException(error); }

    public static void Checkout(Store db, long user, Input x)
    {
        var items = x.Id == 0 ? db.Rows("SELECT p.*,c.qty FROM Products p JOIN Cart c ON c.product=p.id WHERE c.user=@p0", user)
            : db.Rows("SELECT *,1 AS qty FROM Products WHERE id=@p0", x.Id);
        Require(items.Count > 0, "Нет товаров для заказа.");
        // Цена и остаток всегда берутся из базы. Итог клиента нужен для сравнения.
        long sum = items.Sum(i => (long)i["price"] * (long)i["qty"]);
        Require(sum == x.Total, "Сумма изменилась. Обновите каталог.");
        var destination = (x.Name ?? "").Trim();
        if (x.Point == 0) Require(sum > 60000 && destination != "", "Для доставки нужны адрес и сумма свыше 600 ₽.");
        else
        {
            var point = db.Rows("SELECT name FROM Points WHERE id=@p0 AND active=1", x.Point).FirstOrDefault();
            Require(point != null, "Выберите действующий ПВЗ.");
            destination = (string)point["name"];
        }
        db.Run("INSERT INTO Orders(user,status,point,destination,total) VALUES(@p0,'Оформлен',@p1,@p2,@p3)", user, x.Point == 0 ? null : x.Point, destination, sum);
        var order = db.Rows("SELECT last_insert_rowid() id")[0]["id"];
        foreach (var i in items)
        {
            Require(db.Run("UPDATE Products SET stock=stock-@p0 WHERE id=@p1 AND active=1 AND stock>=@p0", i["qty"], i["id"]) == 1, "Недостаточно товара на складе или продажа остановлена.");
            db.Run("INSERT INTO Lines VALUES(@p0,@p1,@p2,@p3,@p4)", order, i["id"], i["name"], i["qty"], i["price"]);
        }
        if (x.Id == 0) db.Run("DELETE FROM Cart WHERE user=@p0", user);
    }

}
