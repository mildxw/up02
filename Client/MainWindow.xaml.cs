using System.IO;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Market;

public partial class MainWindow : Window
{
    [STAThread] public static void Main() => new Application().Run(new MainWindow());
    readonly HttpClient api = new() { BaseAddress = new Uri("http://127.0.0.1:5184/"), Timeout = TimeSpan.FromSeconds(8) };
    JsonNode data;
    bool admin;
    string login = "";
    const string Purple = "#654CD9", Ink = "#252740", Muted = "#62657F";
    static Brush ColorOf(string c) => (Brush)new BrushConverter().ConvertFromString(c);
    static T Put<T>(Panel p, T element) where T : UIElement { p.Children.Add(element); return element; }
    static WrapPanel Row(Panel p) => Put(p, new WrapPanel { Margin = new Thickness(0, 4, 0, 5) });
    static StackPanel Card(Panel p, double width = double.NaN)
    {
        var box = new StackPanel();
        Put(p, new Border { Width = width, Child = box, CornerRadius = new CornerRadius(16), Background = Brushes.White, Padding = new Thickness(15), Margin = new Thickness(4, 5, 6, 6) });
        return box;
    }
    static TextBlock Label(Panel p, string text, int size = 15, string color = Ink) => Put(p, new TextBlock
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
        Foreground = ColorOf(color),
        FontSize = size,
        FontWeight = size >= 17 ? FontWeights.SemiBold : FontWeights.Normal,
        Margin = new Thickness(4, 3, 4, 6)
    });
    static TextBox Field(Panel p, string hint, string value = "", int width = 325)
    {
        var box = Put(p, new StackPanel { Margin = new Thickness(4), HorizontalAlignment = HorizontalAlignment.Left });
        Label(box, hint, 13, Muted);
        return Put(box, new TextBox { Text = value, Width = width, Padding = new Thickness(8), BorderBrush = ColorOf("#CFD0DF") });
    }
    static ComboBox Choice(Panel p, IEnumerable<string> items, int selected = 0, int width = 235)
    {
        var box = Put(p, new ComboBox { Width = width, Margin = new Thickness(4), Padding = new Thickness(7), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom });
        box.ItemsSource = items.ToList(); box.SelectedIndex = selected; return box;
    }
    Button Btn(Panel p, string caption, Action click, bool primary = false, bool enabled = true)
    {
        var b = Put(p, new Button { Content = caption, IsEnabled = enabled, Background = ColorOf(primary ? Purple : "#EFEDFB"), Foreground = primary ? Brushes.White : ColorOf("#463B84") });
        b.Click += (_, _) => Guard(click); return b;
    }
    void Guard(Action action)
    {
        try { action(); }
        catch (Exception e) { MessageBox.Show(e is HttpRequestException ? "Нет связи с API. Запустите сервер и нажмите «Обновить»." : e.Message, "GMWOG"); }
    }
    JsonNode Send(string path, object payload)
    {
        using var response = api.PostAsJsonAsync(path, payload).GetAwaiter().GetResult();
        var s = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        if (!response.IsSuccessStatusCode) throw new Exception(s.StartsWith("\"") ? JsonNode.Parse(s).ToString() : "Действие недоступно. Проверьте права или войдите заново.");
        return JsonNode.Parse(s);
    }
    void RefreshData() => data = api.GetFromJsonAsync<JsonNode>("market").GetAwaiter().GetResult();
    void Save(string path, object payload, Action next) { Send(path, payload); RefreshData(); next(); }
    IEnumerable<JsonNode> All(string table) => data[table].AsArray();
    static int N(JsonNode item, string key = "id") => int.Parse(item[key].ToString());
    static long Cost(JsonNode item, string key = "price") => long.Parse(item[key].ToString());
    static string Rub(long n) => (n / 100m).ToString("0.##") + " ₽";
    static int Money(string value) => checked((int)decimal.Round(decimal.Parse(value.Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture) * 100));
    static bool Available(JsonNode item) => N(item, "active") == 1 && N(item, "stock") > 0;
    public MainWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => { Menu(); Guard(() => { RefreshData(); Catalog(); }); };
    }
    void Menu()
    {
        Nav.Children.Clear();
        Label(Nav, "GMWOG", 27, "#CDC4FF"); Label(Nav, login == "" ? "Гость" : login + (admin ? " • Админ" : ""), 15, "#FFFFFF");
        Label(Nav, " ", 12);
        Btn(Nav, "Каталог", () => { RefreshData(); Catalog(); }, true);
        if (login != "")
        {
            Btn(Nav, "Избранное", () => Catalog(true)); Btn(Nav, "Корзина", Cart);
            Btn(Nav, "Мои заказы", () => Orders());
            if (admin) Btn(Nav, "Управление", Manage);
            Btn(Nav, "Выйти", () =>
            {
                try { Send("logout", new { }); } finally { api.DefaultRequestHeaders.Authorization = null; admin = false; login = ""; Menu(); Body.Children.Clear(); RefreshData(); Catalog(); }
            });
        }
        else Btn(Nav, "Войти / создать", () => Auth());
        Btn(Nav, "Обновить", () => { RefreshData(); Catalog(); });
    }
    void Page(string title)
    {
        Body.Children.Clear(); Scroll.ScrollToTop(); Label(Body, title, 29);
    }
    void Auth(bool signup = false)
    {
        Page(signup ? "Регистрация" : "Вход в аккаунт");
        var p = Card(Body); var user = Field(p, "Логин");
        PasswordBox Password(string title)
        {
            Label(p, title, 13, Muted); return Put(p, new PasswordBox { Width = 325, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(4), Padding = new Thickness(8) });
        }
        var pass = Password("Пароль • от 6 символов"); var repeat = signup ? Password("Повторите пароль") : null;
        var r = Row(p);
        Btn(r, signup ? "Создать аккаунт" : "Войти", () =>
        {
            var result = Send(signup ? "register" : "login", new { name = user.Text, password = pass.Password, repeat = repeat?.Password });
            api.DefaultRequestHeaders.Authorization = new("Bearer", result["token"].ToString());
            login = user.Text.Trim(); admin = result["admin"].GetValue<bool>(); Menu(); RefreshData(); Catalog();
        }, true);
        Btn(r, signup ? "Уже есть аккаунт" : "Регистрация", () => Auth(!signup));
    }
    static string Folder => Path.Combine(AppContext.BaseDirectory, "Images");
    static void Photo(Panel p, JsonNode i)
    {
        var path = Path.Combine(Folder, Path.GetFileName(i["image"].ToString()));
        if (File.Exists(path)) Put(p, new Image { Source = new BitmapImage(new Uri(path)), Height = 156, Stretch = Stretch.Uniform });
        else Label(p, "Нет изображения");
    }
    void Catalog(bool fav = false)
    {
        Page(fav ? "Избранное" : "Каталог");
        var r = Row(Body);
        var search = Field(r, "Поиск по названию", "", 205);
        var cats = All("categories").ToList();
        var cat = Choice(r, cats.Select(i => i["name"].ToString()).Prepend("Все категории"), 0, 175);
        var min = Field(r, "От, ₽", "", 90); var max = Field(r, "До, ₽", "", 90);
        var grid = new WrapPanel();
        void Filter()
        {
            var low = min.Text == "" ? 0 : Money(min.Text); var high = max.Text == "" ? int.MaxValue : Money(max.Text);
            grid.Children.Clear();
            foreach (var i in All("products"))
            {
                if ((fav && N(i, "fav") == 0) || !i["name"].ToString().Contains(search.Text.Trim(), StringComparison.OrdinalIgnoreCase)
                 || (cat.SelectedIndex > 0 && N(i, "category") != N(cats[cat.SelectedIndex - 1])) || Cost(i) < low || Cost(i) > high) continue;
                var box = Card(grid, 286); Photo(box, i); Label(box, i["name"].ToString(), 19);
                Label(box, Rub(Cost(i)) + "    •    ★ " + (i["rating"]?.ToString() ?? "нет оценок"), 17, Purple);
                Label(box, Available(i) ? $"В наличии: {i["stock"]} уп. по {i["pack"]} шт." : "Нет в продаже", 14, Muted);
                var bar = Row(box); Btn(bar, "Подробнее", () => Detail(i));
                if (login != "") Btn(bar, fav ? "В корзину" : "+ В корзину", () => Save(fav ? "move" : "cart", new { id = N(i), qty = N(i, "qty") + 1 }, Cart), true, Available(i));
                if (fav) Btn(box, "Убрать из избранного", () => Save("favorite", new { id = N(i), active = false }, () => Catalog(true)));
            }
            if (grid.Children.Count == 0) Label(grid, "Здесь пока нет товаров.");
        }
        Btn(r, "Найти", Filter, true).VerticalAlignment = VerticalAlignment.Bottom;
        Btn(r, "Сброс", () => Catalog(fav)).VerticalAlignment = VerticalAlignment.Bottom;
        Put(Body, grid); Filter();
    }
    void Detail(JsonNode i)
    {
        Page(i["name"].ToString()); var box = Card(Body); Photo(box, i);
        Label(box, All("categories").First(c => N(c) == N(i, "category"))["name"] + "   /   " + i["description"]);
        Label(box, $"{Rub(Cost(i))}   •   {i["pack"]} шт. в упаковке   •   Остаток: {i["stock"]}   •   ★ {i["rating"]?.ToString() ?? "—"}", 17);
        int id = N(i);
        void Again() => Detail(All("products").First(v => N(v) == id));
        var r = Row(box);
        if (login != "")
        {
            Btn(r, "Купить сейчас", () => Checkout(i), true, Available(i));
            Btn(r, "В корзину", () => Save("cart", new { id, qty = N(i, "qty") + 1 }, Cart), false, Available(i));
            Btn(r, N(i, "fav") == 1 ? "Убрать из избранного" : "В избранное", () => Save("favorite", new { id, active = N(i, "fav") == 0 }, Again));
        }
        else Btn(r, "Войти для покупки", () => Auth(), true);
        Label(Body, "Отзывы", 21);
        if (login != "")
        {
            var bar = Row(Body); var stars = Choice(bar, new[] { "1 ★", "2 ★", "3 ★", "4 ★", "5 ★" }, 4, 85);
            var text = Field(bar, "Ваш отзыв • повторная отправка обновит его", "", 360);
            Btn(bar, "Отправить", () => Save("review", new { id, rating = stars.SelectedIndex + 1, name = text.Text }, Again), true).VerticalAlignment = VerticalAlignment.Bottom;
        }
        foreach (var v in All("reviews").Where(v => N(v, "product") == id))
        {
            var review = Card(Body); Label(review, $"{v["login"]}   •   {v["rating"]} ★", 17); Label(review, v["body"].ToString());
            if (admin) Btn(review, "Удалить отзыв", () => Save("moderate", new { id = N(v) }, Again));
        }
    }
}
