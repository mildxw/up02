using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Text.Json.Nodes;
using System.IO;
namespace Market;

public partial class MainWindow
{
    IEnumerable<JsonNode> Basket() => All("products").Where(x => N(x, "qty") > 0);
    void EmptyCart()
    {
        var panel = Card(Body, 386);
        var picture = new BitmapImage(new Uri("pack://application:,,,/Assets/vitya.jpg"));
        var meme = Put(panel, new Border
        {
            Width = 272, Height = 272,
            Margin = new Thickness(0, 8, 0, 12),
            CornerRadius = new CornerRadius(14),
            Background = new ImageBrush(picture) { Stretch = Stretch.Uniform }
        });
        System.Windows.Automation.AutomationProperties.SetName(meme, "Витя, где ням ням?");
        Label(panel, "Корзина пока пуста", 21).TextAlignment = TextAlignment.Center;
        var browse = Btn(panel, "В каталог", () => { RefreshData(); Catalog(); }, true);
        browse.Width = 172;
        browse.Margin = new Thickness(0, 8, 0, 7);
        browse.HorizontalAlignment = HorizontalAlignment.Center;
    }

    void Cart()
    {
        Page("Корзина");
        if (!Basket().Any()) { EmptyCart(); return; }
        foreach (var i in Basket())
        {
            int id = N(i), q = N(i, "qty");
            var card = Card(Body);
            Label(card, $"{i["name"]}    •    {Rub(Cost(i))} × {q} = {Rub(Cost(i) * q)}", 19);
            var r = Row(card);
            Btn(r, "−", () => Save("cart", new { id, qty = Math.Min(q - 1, N(i, "stock")) }, Cart));
            Label(r, q.ToString(), 18);
            Btn(r, "+", () => Save("cart", new { id, qty = q + 1 }, Cart), false, q < N(i, "stock") && Available(i));
            Btn(r, "Удалить", () => Save("cart", new { id, qty = 0 }, Cart));
            if (!Available(i) || q > N(i, "stock")) Label(card, "Проверьте остаток или удалите позицию.");
        }
        Label(Body, "Итого   " + Rub(Basket().Sum(i => Cost(i) * N(i, "qty"))), 22);
        Btn(Row(Body), "Оформить корзину", () => Checkout(null), true, Basket().All(i => Available(i) && N(i, "qty") <= N(i, "stock")));
    }
    void Checkout(JsonNode one)
    {
        Page("Оформление заказа");
        var box = Card(Body);
        long total = 0;
        foreach (var i in one == null ? Basket() : new[] { one })
        {
            int q = one == null ? N(i, "qty") : 1;
            Label(box, $"{i["name"]}    × {q}     {Rub(Cost(i) * q)}");
            total += Cost(i) * q;
        }
        Label(box, "К оплате   " + Rub(total), 22, Purple);
        Label(box, "Способ получения", 17);
        var points = All("points").Where(p => N(p, "active") == 1).ToList();
        var options = points.Select(p => "ПВЗ • " + p["name"]).ToList();
        if (total > 60000) options.Add("Доставка по адресу"); else Label(box, "Доставка доступна при сумме свыше 600 ₽.");
        if (options.Count == 0) { Label(box, "Нет действующих пунктов выдачи."); return; }
        var pick = Choice(box, options, 0, 420);
        var address = Field(box, "Адрес доставки", "", 410);
        void Toggle() => ((FrameworkElement)address.Parent).Visibility = pick.SelectedIndex == points.Count ? Visibility.Visible : Visibility.Collapsed;
        pick.SelectionChanged += (_, _) => Toggle(); Toggle();
        Btn(Row(box), "Подтвердить заказ", () => Save("checkout", new
        {
            id = one == null ? 0 : N(one),
            total,
            name = address.Text,
            point = pick.SelectedIndex == points.Count ? 0 : N(points[pick.SelectedIndex])
        }, () => Orders()), true);
    }
    void Orders(bool everyone = false, bool older = false)
    {
        Page(everyone ? "Заказы покупателей" : "Мои заказы");
        Btn(Row(Body), older ? "Показать сначала новые" : "Показать сначала старые", () => { RefreshData(); Orders(everyone, !older); });
        var orders = All("orders").Where(x => everyone || x["login"].ToString() == login);
        if (older) orders = orders.Reverse();
        if (!orders.Any()) Label(Body, "Заказов пока нет.");
        foreach (var o in orders)
        {
            var p = Card(Body);
            Label(p, $"№ {o["id"]}   •   {o["created"]} UTC   •   {o["login"]}   •   {o["status"]}", 18);
            Label(p, (o["point"] == null ? "Доставка" : "ПВЗ") + "   /   " + o["destination"]);
            Label(p, "Итого   " + Rub(Cost(o, "total")), 18, Purple);
            var exp = Put(p, new Expander { Header = "Состав заказа", Margin = new Thickness(5) });
            var inner = new StackPanel(); exp.Content = inner;
            foreach (var l in All("lines").Where(l => N(l, "sale") == N(o)))
                Label(inner, $"{l["title"]}    •    {Rub(Cost(l))} × {l["qty"]} = {Rub(Cost(l) * N(l, "qty"))}");
            if (everyone)
            {
                string[] states = { "Оформлен", "В обработке", "Передан в доставку", "Готов к выдаче", "Получен", "Отменён" };
                var bar = Row(p); var status = Choice(bar, states, Array.IndexOf(states, o["status"].ToString()));
                Btn(bar, "Сменить статус", () => Save("status", new { id = N(o), name = status.SelectedItem.ToString() }, () => Orders(true, older)), true, !new[] { "Отменён", "Получен" }.Contains(o["status"].ToString()));
            }
        }
    }
}
