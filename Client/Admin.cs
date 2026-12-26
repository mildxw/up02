using System.Windows;
using System.Windows.Controls;
using System.Text.Json.Nodes;
using System.IO;
namespace Market;

public partial class MainWindow
{
    void Manage()
    {
        Page("Управление магазином");
        var r = Row(Body);
        Btn(r, "Новый товар", () => Edit(null), true);
        Btn(r, "Категории", () => DirectoryPage(false)); Btn(r, "Пункты выдачи", () => DirectoryPage(true));
        Btn(r, "Все заказы", () => { RefreshData(); Orders(true); });
        Label(Body, "Для модерации отзывов откройте карточку товара.", 14, Muted);
        foreach (var i in All("products"))
        {
            var box = Card(Body);
            Label(box, $"{i["name"]}    •    {Rub(Cost(i))}    •    Остаток: {i["stock"]}    •    " + (N(i, "active") == 1 ? "Активен" : "Скрыт от покупки"), 18);
            var bar = Row(box); Btn(bar, "Редактировать", () => Edit(i)); Btn(bar, "Отзывы", () => Detail(i));
        }
    }
    void DirectoryPage(bool points)
    {
        Page(points ? "Пункты выдачи" : "Категории");
        void Line(JsonNode item)
        {
            var r = Row(Card(Body));
            var name = Field(r, item == null ? "Новая запись" : "Название / адрес", item?["name"].ToString() ?? "");
            var check = new CheckBox { Content = "Действует", IsChecked = item == null || !points || N(item, "active") == 1, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(10) };
            if (points) Put(r, check);
            Btn(r, item == null ? "Добавить" : "Сохранить", () => Save(points ? "point" : "category", new { id = item == null ? 0 : N(item), name = name.Text, active = check.IsChecked == true }, () => DirectoryPage(points)), true).VerticalAlignment = VerticalAlignment.Bottom;
        }
        Line(null); foreach (var i in All(points ? "points" : "categories")) Line(i);
    }
    void Edit(JsonNode item)
    {
        Page(item == null ? "Новый товар" : "Редактирование товара");
        var p = Card(Body);
        string Value(string key, string fallback = "") => item?[key]?.ToString() ?? fallback;
        var name = Field(p, "Название", Value("name"), 440);
        var desc = Field(p, "Описание", Value("description"), 440);
        var bar = Row(p);
        var price = Field(bar, "Цена, ₽", item == null ? "" : (Cost(item) / 100m).ToString(), 135);
        var stock = Field(bar, "На складе", Value("stock", "0"), 130);
        var pack = Field(bar, "Штук в упаковке", Value("pack", "1"), 145);
        var cats = All("categories").ToList();
        Label(p, "Категория", 13, Muted);
        var cat = Choice(p, cats.Select(c => c["name"].ToString()), item == null ? 0 : cats.FindIndex(c => N(c) == N(item, "category")));
        Label(p, "Фотография", 13, Muted);
        var files = Directory.GetFiles(Folder).Select(f => Path.GetFileName(f)).ToList();
        var images = Choice(p, files, Math.Max(0, files.IndexOf(Value("image"))), 370);
        Btn(Row(p), "Добавить файл…", () =>
        {
            var d = new Microsoft.Win32.OpenFileDialog { Filter = "Фотографии|*.png;*.jpg;*.jpeg" };
            if (d.ShowDialog() != true) return;
            var decoder = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri(d.FileName));
            if (decoder.PixelWidth < 1) throw new Exception("Ошибка чтения изображения.");
            var file = Guid.NewGuid().ToString("N") + Path.GetExtension(d.FileName);
            File.Copy(d.FileName, Path.Combine(Folder, file)); files.Add(file);
            images.ItemsSource = files.ToArray(); images.SelectedItem = file;
        });
        var active = Put(p, new CheckBox { Content = "Доступен для покупки", IsChecked = Value("active", "1") == "1", Margin = new Thickness(5, 10, 5, 10) });
        Btn(Row(p), "Сохранить товар", () => Save("product", new
        {
            id = item == null ? 0 : N(item),
            name = name.Text,
            description = desc.Text,
            price = Money(price.Text),
            stock = int.Parse(stock.Text),
            pack = int.Parse(pack.Text),
            category = N(cats[cat.SelectedIndex]),
            image = images.SelectedItem.ToString(),
            active = active.IsChecked == true
        }, Manage), true);
    }
}
