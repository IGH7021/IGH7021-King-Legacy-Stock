using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace KingLegacyStock.Desktop;

public partial class MainWindow : Window
{
    private static readonly string[] DefaultCategories = ["ดาบ", "ผลปีศาจ", "ของวัตถุดิบ", "ของแต่ง", "Game Pass", "อื่นๆ"];
    private static readonly TimeZoneInfo BangkokTimeZone = FindBangkokTimeZone();
    private readonly ApiClient _api = new();
    private readonly DispatcherTimer _syncTimer = new() { Interval = TimeSpan.FromSeconds(5) };
    private string? _token;
    private JsonObject? _state;
    private bool _admin;
    private bool _isSyncing;
    private bool _isSaving;
    private bool _suppressChecklistSave;
    private string _stockTab = "products";
    private List<ProductRow> _products = [];
    private List<SaleRow> _sales = [];
    private ObservableCollection<ChecklistRow> _checklist = [];

    public MainWindow()
    {
        InitializeComponent();
        _syncTimer.Tick += async (_, _) =>
        {
            if (_token is null || _isSyncing || _isSaving) return;
            _isSyncing = true;
            try { await RefreshDataAsync(); }
            catch (Exception ex) { StatusText.Text = $"ซิงก์ข้อมูลไม่สำเร็จ: {ex.Message}"; }
            finally { _isSyncing = false; }
        };
        ChecklistGrid.ItemsSource = _checklist;
        SaleDateInput.SelectedDate = BangkokNow().Date;
    }

    private async void LoginButton_OnClick(object sender, RoutedEventArgs e) => await LoginAsync();

    private async void KeyInput_OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        await LoginAsync();
    }

    private async Task LoginAsync()
    {
        var key = KeyInput.Password.Trim();
        if (key.Length == 0)
        {
            LoginStatus.Text = "กรุณากรอก Access Key";
            return;
        }

        SetLoginBusy(true);
        try
        {
            var login = await _api.LoginAsync(key);
            _token = login["token"]?.GetValue<string>()
                ?? throw new InvalidOperationException("เซิร์ฟเวอร์ไม่ได้ส่งเซสชันกลับมา");
            _admin = login["admin"]?.GetValue<bool>() ?? false;
            var userName = login["user"]?["nickname"]?.ToString();
            if (string.IsNullOrWhiteSpace(userName)) userName = _admin ? "บัญชีผู้ดูแล" : "IGH7021";
            AccountLabel.Text = userName;
            HeaderAccountLabel.Text = userName;
            AdminBadge.Visibility = _admin ? Visibility.Visible : Visibility.Collapsed;
            AdminNavButton.Visibility = _admin ? Visibility.Visible : Visibility.Collapsed;
            await RefreshDataAsync();
            LoginPanel.Visibility = Visibility.Collapsed;
            AppPanel.Visibility = Visibility.Visible;
            ShowPage("dashboard");
            _syncTimer.Start();
            if (_admin) _ = LoadAdminAsync();
        }
        catch (Exception ex)
        {
            _token = null;
            LoginStatus.Text = ex.Message;
        }
        finally
        {
            SetLoginBusy(false);
        }
    }

    private async Task RefreshDataAsync()
    {
        if (_token is null) return;
        var state = await _api.GetStateAsync(_token);
        _state = state;
        _products = (state["products"]?.AsArray() ?? [])
            .OfType<JsonObject>()
            .Select(ProductRow.FromJson)
            .OrderBy(product => product.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        _sales = (state["sales"]?.AsArray() ?? [])
            .OfType<JsonObject>()
            .Select(SaleRow.FromJson)
            .OrderByDescending(sale => sale.Timestamp)
            .ToList();

        ProductsGrid.ItemsSource = FilterProducts();
        LowStockGrid.ItemsSource = _products.Where(product => product.Remaining <= GetStockAlert(state)).ToList();
        FarmGrid.ItemsSource = ReadObjects(state["farmServices"])
            .Select(item => new FarmRow(
                item["id"]?.ToString() ?? "",
                item["name"]?.ToString() ?? "ไม่ระบุชื่อ",
                item["category"]?.ToString() ?? "อื่นๆ",
                FormatBaht(item["pricingMode"]?.ToString() == "hour"
                    ? ReadDecimal(item["hourPrice"] ?? item["ratePrice"])
                    : ReadDecimal(item["ratePrice"] ?? item["price"] ?? item["rate"])),
                item["pricingMode"]?.ToString() == "hour" ? "รายชั่วโมง" : "ตามจำนวน"))
            .ToList();
        CraftingGrid.ItemsSource = ReadObjects(state["recipes"])
            .Select(recipe => new RecipeRow(
                recipe["name"]?.ToString() ?? "ไม่ระบุชื่อ",
                FormatIngredients(recipe["ingredients"]),
                CalculateCraftable(recipe["ingredients"], _products)))
            .ToList();
        UpgradeGrid.ItemsSource = ReadObjects(state["upgradeOrders"])
            .Select(order => new UpgradeRow(
                order["productName"]?.ToString() ?? "ไม่ระบุชื่อ",
                ReadNumber(order["upgradeLevel"]).ToString(CultureInfo.InvariantCulture),
                ReadNumber(order["quantity"]).ToString(CultureInfo.InvariantCulture),
                FormatBaht(ReadDecimal(order["money"])),
                FormatDate(order["date"])))
            .ToList();

        RefreshSaleProductOptions();
        RefreshDashboard(state);
        RefreshSalesView();
        RefreshReports(state);
        RefreshChecklist(state);
        ApplyStockTab(_stockTab);
        StatusText.Text = $"ซิงก์ข้อมูลล่าสุด {BangkokNow():HH:mm:ss}";
    }

    private void RefreshDashboard(JsonObject state)
    {
        var farmOrders = ReadObjects(state["farmOrders"]);
        var upgradeOrders = ReadObjects(state["upgradeOrders"]);
        var totalRevenue = _sales.Sum(sale => sale.Money)
            + farmOrders.Sum(order => ReadDecimal(order["money"]))
            + upgradeOrders.Sum(order => ReadDecimal(order["money"]));
        var totalQuantity = _sales.Sum(sale => sale.Quantity)
            + farmOrders.Sum(order => ReadDecimal(order["pricingMode"]?.ToString() == "hour" ? order["hours"] : order["quantity"]))
            + upgradeOrders.Sum(order => ReadDecimal(order["quantity"]));
        var stockRemaining = _products.Sum(product => product.Remaining);
        var orderCount = _sales.Count + farmOrders.Count() + upgradeOrders.Count();

        TotalSales.Text = FormatBaht(totalRevenue);
        TotalSold.Text = $"{FormatNumber(totalQuantity)} ชิ้น";
        SaleCount.Text = FormatNumber(orderCount);
        StockCount.Text = $"{FormatNumber(stockRemaining)} ชิ้น";

        var todayKey = BangkokNow().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var todaysSales = _sales.Where(sale => DateKey(sale.Timestamp) == todayKey).ToList();
        var todaysFarm = farmOrders.Where(order => DateKey(order["date"]) == todayKey).ToList();
        var todaysUpgrades = upgradeOrders.Where(order => DateKey(order["date"]) == todayKey).ToList();
        var todayMoney = todaysSales.Sum(sale => sale.Money)
            + todaysFarm.Sum(order => ReadDecimal(order["money"]))
            + todaysUpgrades.Sum(order => ReadDecimal(order["money"]));
        var todayQuantity = todaysSales.Sum(sale => sale.Quantity)
            + todaysFarm.Sum(order => ReadDecimal(order["pricingMode"]?.ToString() == "hour" ? order["hours"] : order["quantity"]))
            + todaysUpgrades.Sum(order => ReadDecimal(order["quantity"]));
        var todayOrderCount = todaysSales.Count + todaysFarm.Count() + todaysUpgrades.Count();
        TodaySales.Text = FormatBaht(todayMoney);
        TodayQuantity.Text = FormatNumber(todayQuantity);
        TodayOrders.Text = FormatNumber(todayOrderCount);
        TodayAverage.Text = FormatBaht(todayOrderCount == 0 ? 0 : todayMoney / todayOrderCount);

        var bestSellers = _sales
            .GroupBy(sale => sale.ProductName)
            .Select(group => new BestSellerRow(group.Key, FormatNumber(group.Sum(sale => sale.Quantity)), FormatBaht(group.Sum(sale => sale.Money)), group.Sum(sale => sale.Quantity)))
            .OrderByDescending(row => row.SortQuantity)
            .Take(8)
            .ToList();
        BestSellersGrid.ItemsSource = bestSellers;
        ReportBestSellersGrid.ItemsSource = bestSellers;
        ActivityGrid.ItemsSource = BuildActivityRows(state).Take(12).ToList();
    }

    private void RefreshReports(JsonObject state)
    {
        ReportTotal.Text = FormatBaht(_sales.Sum(sale => sale.Money));
        ReportQuantity.Text = FormatNumber(_sales.Sum(sale => sale.Quantity));
        ReportCount.Text = FormatNumber(_sales.Count);

        var days = Enumerable.Range(0, 7)
            .Select(offset => BangkokNow().Date.AddDays(-6 + offset))
            .Select(date =>
            {
                var key = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var daySales = _sales.Where(sale => DateKey(sale.Timestamp) == key).ToList();
                var farmMoney = ReadObjects(state["farmOrders"]).Where(order => DateKey(order["date"]) == key).Sum(order => ReadDecimal(order["money"]));
                var upgradeMoney = ReadObjects(state["upgradeOrders"]).Where(order => DateKey(order["date"]) == key).Sum(order => ReadDecimal(order["money"]));
                return new DailyReportRow(date.ToString("ddd dd/MM", CultureInfo.GetCultureInfo("th-TH")),
                    FormatNumber(daySales.Count), FormatBaht(daySales.Sum(sale => sale.Money) + farmMoney + upgradeMoney));
            }).ToList();
        SevenDayGrid.ItemsSource = days;
    }

    private void RefreshChecklist(JsonObject state)
    {
        _suppressChecklistSave = true;
        try
        {
            var key = BangkokNow().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var tasks = state["dailyChecklist"]?[key] as JsonArray ?? [];
            _checklist = new ObservableCollection<ChecklistRow>(tasks.OfType<JsonObject>()
                .Where(task => task["id"] is not null && task["text"] is not null)
                .Select(task => new ChecklistRow(
                    task["id"]!.ToString(),
                    task["text"]!.ToString(),
                    task["completed"]?.GetValue<bool>() ?? false,
                    FormatShortTime(task["createdAt"]))));
            foreach (var task in _checklist)
                task.CompletedChanged = row => _ = SetChecklistCompletionAsync(row);
            ChecklistGrid.ItemsSource = _checklist;
        }
        finally
        {
            _suppressChecklistSave = false;
        }
    }

    private void RefreshSaleProductOptions()
    {
        var selectedId = (SaleProductSelect.SelectedItem as ProductRow)?.Id;
        var available = _products.Where(product => product.Remaining > 0 || product.IsGamePass).ToList();
        SaleProductSelect.ItemsSource = available;
        SaleProductSelect.DisplayMemberPath = nameof(ProductRow.Name);
        SaleProductSelect.SelectedValuePath = nameof(ProductRow.Id);
        SaleProductSelect.SelectedItem = available.FirstOrDefault(product => product.Id == selectedId)
            ?? available.FirstOrDefault();
        UpdateSuggestedSaleAmount();
    }

    private void RefreshSalesView()
    {
        var filtered = _sales.AsEnumerable();
        if (SalesFromDate.SelectedDate is DateTime from)
            filtered = filtered.Where(sale => sale.LocalDate.Date >= from.Date);
        if (SalesToDate.SelectedDate is DateTime to)
            filtered = filtered.Where(sale => sale.LocalDate.Date <= to.Date);
        var visible = filtered.ToList();
        SalesView.ItemsSource = visible;
        var total = visible.Sum(sale => sale.Money);
        SalesRangeSummary.Text = $"{visible.Count} รายการ  ·  รวม {FormatBaht(total)}";
    }

    private IEnumerable<ActivityRow> BuildActivityRows(JsonObject state)
    {
        var rows = new List<ActivityRow>();
        foreach (var activity in ReadObjects(state["activityLog"]))
            rows.Add(new ActivityRow(
                activity["text"]?.ToString() ?? activity["type"]?.ToString() ?? "กิจกรรม",
                activity["sub"]?.ToString() ?? "",
                FormatShortTime(activity["ts"]),
                Timestamp(activity["ts"])));
        foreach (var sale in _sales)
            rows.Add(new ActivityRow($"ขาย {sale.ProductName}", $"{FormatNumber(sale.Quantity)} ชิ้น · {FormatBaht(sale.Money)}", FormatShortTime(sale.Timestamp), sale.Timestamp));
        return rows.OrderByDescending(row => row.SortTimestamp);
    }

    private IEnumerable<ProductRow> FilterProducts()
    {
        var search = ProductSearch?.Text?.Trim() ?? "";
        var products = _products.AsEnumerable();
        if (!string.IsNullOrEmpty(search))
            products = products.Where(product => product.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                || product.Category.Contains(search, StringComparison.CurrentCultureIgnoreCase));
        return products;
    }

    private async Task MutateStateAsync(Action<JsonObject> mutation, string successMessage)
    {
        if (_token is null || _isSaving) return;
        _isSaving = true;
        SetMainBusy(true);
        try
        {
            var latest = await _api.GetStateAsync(_token);
            mutation(latest);
            await _api.SaveStateAsync(_token, latest);
            await RefreshDataAsync();
            StatusText.Text = successMessage;
        }
        finally
        {
            SetMainBusy(false);
            _isSaving = false;
        }
    }

    private async Task AdjustStockAsync(int delta)
    {
        if (ProductsGrid.SelectedItem is not ProductRow selected || selected.IsGamePass)
        {
            StatusText.Text = "เลือกสินค้าในคลังก่อน (Game Pass จัดการสต็อกแยกตาม Gift/Trade)";
            return;
        }
        try
        {
            await MutateStateAsync(state =>
            {
                var product = FindProduct(state, selected.Id);
                if (product is null) throw new InvalidOperationException("ไม่พบสินค้าในข้อมูลล่าสุด");
                var stock = ReadDecimal(product["stock"]);
                var sold = ReadDecimal(product["sold"]);
                if (stock + delta < sold) throw new InvalidOperationException("สต็อกคงเหลือหลังปรับต้องไม่ติดลบ");
                product["stock"] = stock + delta;
                AddActivity(state, "product", delta > 0 ? "เพิ่มสต็อก" : "ปรับสต็อก", selected.Name, $"{stock} → {stock + delta}");
            }, $"ปรับสต็อก “{selected.Name}” แล้ว");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async Task RestockAsync()
    {
        if (ProductsGrid.SelectedItem is not ProductRow selected || selected.IsGamePass)
        {
            StatusText.Text = "เลือกสินค้าทั่วไปในคลังก่อน";
            return;
        }
        var amount = PromptNumber("เติมสต็อก", $"เติมสต็อกสินค้า {selected.Name}", 1);
        if (amount is null) return;
        try
        {
            await MutateStateAsync(state =>
            {
                var product = FindProduct(state, selected.Id) ?? throw new InvalidOperationException("ไม่พบสินค้าในข้อมูลล่าสุด");
                var oldStock = ReadDecimal(product["stock"]);
                product["stock"] = oldStock + amount.Value;
                product["restockHistory"] ??= new JsonArray();
                product["restockHistory"]!.AsArray().Add(new JsonObject
                {
                    ["date"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    ["amount"] = amount.Value,
                    ["from"] = oldStock,
                    ["to"] = oldStock + amount.Value,
                });
                AddActivity(state, "product", "เติมสต็อก", selected.Name, $"+{amount.Value}");
            }, $"เติมสต็อก “{selected.Name}” แล้ว");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async Task SaveProductAsync(ProductDraft draft, string? id)
    {
        if (string.IsNullOrWhiteSpace(draft.Name)) throw new InvalidOperationException("กรุณาระบุชื่อสินค้า");
        if (draft.Stock < 0 || draft.Rate <= 0) throw new InvalidOperationException("จำนวนสต็อกหรือเรทไม่ถูกต้อง");
        await MutateStateAsync(state =>
        {
            var products = state["products"]?.AsArray() ?? throw new InvalidOperationException("ไม่พบรายการสินค้า");
            if (id is not null)
            {
                var product = FindProduct(state, id) ?? throw new InvalidOperationException("ไม่พบสินค้าในข้อมูลล่าสุด");
                if (product["category"]?.ToString() == "Game Pass")
                    throw new InvalidOperationException("การแก้ไข Game Pass ใช้ช่อง Gift/Trade แยกในเว็บ เพื่อป้องกันสต็อกสูญหาย");
                product["name"] = draft.Name.Trim();
                product["category"] = draft.Category;
                product["stock"] = draft.Stock;
                product["unitsPerBaht"] = draft.Rate;
                product["rarity"] = draft.Rarity;
                product["description"] = draft.Description;
                AddActivity(state, "product", "แก้ไขสินค้า", draft.Name.Trim(), "");
            }
            else
            {
                var product = new JsonObject
                {
                    ["id"] = $"p_{Guid.NewGuid():N}",
                    ["name"] = draft.Name.Trim(),
                    ["category"] = draft.Category,
                    ["source"] = "custom",
                    ["tradeability"] = "tradable",
                    ["image"] = null,
                    ["rarity"] = draft.Rarity,
                    ["stock"] = draft.Stock,
                    ["sold"] = 0,
                    ["crafted"] = 0,
                    ["unitsPerBaht"] = draft.Rate,
                    ["description"] = draft.Description,
                    ["createdAt"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                    ["restockHistory"] = new JsonArray(),
                };
                products.Add(product);
                AddActivity(state, "product", "เพิ่มสินค้า", draft.Name.Trim(), "");
            }
        }, id is null ? "เพิ่มสินค้าแล้ว" : "บันทึกการแก้ไขสินค้าแล้ว");
    }

    private async Task RecordSaleAsync()
    {
        if (SaleProductSelect.SelectedItem is not ProductRow selected)
        {
            ShowError("กรุณาเลือกสินค้าที่จะขาย");
            return;
        }
        if (!decimal.TryParse(SaleQuantityInput.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var quantity)
            || quantity <= 0)
        {
            ShowError("จำนวนที่ขายต้องมากกว่า 0");
            return;
        }
        if (!decimal.TryParse(SaleMoneyInput.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var money)
            || money < 0)
        {
            ShowError("ยอดขายต้องเป็นจำนวนเงินที่ถูกต้อง");
            return;
        }
        var saleDate = SaleDateInput.SelectedDate ?? BangkokNow().Date;
        var date = new DateTimeOffset(DateTime.SpecifyKind(saleDate, DateTimeKind.Unspecified), TimeSpan.FromHours(7))
            .ToUnixTimeMilliseconds();
        var method = SaleMethodSelect.SelectedItem?.ToString() ?? "gift";
        try
        {
            await MutateStateAsync(state =>
            {
                var product = FindProduct(state, selected.Id) ?? throw new InvalidOperationException("ไม่พบสินค้าในข้อมูลล่าสุด");
                var gamePass = product["category"]?.ToString() == "Game Pass" && product["gamePass"] is JsonObject;
                if (gamePass)
                {
                    if (quantity != decimal.Truncate(quantity)) throw new InvalidOperationException("จำนวน Game Pass ต้องเป็นจำนวนเต็ม");
                    var variant = product["gamePass"]?[method] as JsonObject
                        ?? throw new InvalidOperationException("ไม่พบตัวเลือก Gift/Trade");
                    var variantStock = variant["stock"] is null ? decimal.MaxValue : ReadDecimal(variant["stock"]);
                    var variantSold = ReadDecimal(variant["sold"]);
                    if (variantStock - variantSold < quantity) throw new InvalidOperationException("Game Pass ตัวเลือกนี้มีสต็อกไม่พอ");
                    variant["sold"] = variantSold + quantity;
                    product["sold"] = ReadDecimal(product["sold"]) + quantity;
                }
                else
                {
                    var available = ReadDecimal(product["stock"]) - ReadDecimal(product["sold"]);
                    if (quantity > available) throw new InvalidOperationException($"สต็อกไม่พอ (คงเหลือ {FormatNumber(available)})");
                    product["sold"] = ReadDecimal(product["sold"]) + quantity;
                }

                state["sales"] ??= new JsonArray();
                var sale = new JsonObject
                {
                    ["id"] = $"s_{Guid.NewGuid():N}",
                    ["productId"] = selected.Id,
                    ["productName"] = selected.Name,
                    ["quantity"] = quantity,
                    ["money"] = decimal.Round(money, 2),
                    ["rate"] = selected.Rate,
                    ["date"] = date,
                    ["note"] = SaleNoteInput.Text.Trim(),
                };
                if (gamePass) sale["deliveryMethod"] = method;
                state["sales"]!.AsArray().Insert(0, sale);
                AddActivity(state, "order", "บันทึกการขาย", selected.Name, $"{FormatNumber(quantity)} ชิ้น · {FormatBaht(money)}");
            }, $"บันทึกการขาย “{selected.Name}” แล้ว");
            SaleQuantityInput.Text = "1";
            SaleMoneyInput.Text = "0";
            SaleNoteInput.Clear();
            SaleDateInput.SelectedDate = BangkokNow().Date;
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async Task AddChecklistTaskAsync()
    {
        var text = ChecklistInput.Text.Trim();
        if (text.Length == 0) return;
        try
        {
            await MutateStateAsync(state =>
            {
                var key = BangkokNow().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                state["dailyChecklist"] ??= new JsonObject();
                state["dailyChecklist"]![key] ??= new JsonArray();
                var tasks = state["dailyChecklist"]![key]!.AsArray();
                if (tasks.Count >= 100) throw new InvalidOperationException("เช็กลิสต์วันนี้เต็มแล้ว");
                tasks.Add(new JsonObject
                {
                    ["id"] = $"task_{Guid.NewGuid():N}",
                    ["text"] = text,
                    ["completed"] = false,
                    ["createdAt"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                });
            }, "เพิ่มกิจกรรมในเช็กลิสต์แล้ว");
            ChecklistInput.Clear();
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async Task SetChecklistCompletionAsync(ChecklistRow row)
    {
        if (_suppressChecklistSave || _token is null) return;
        try
        {
            await MutateStateAsync(state =>
            {
                var key = BangkokNow().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var task = (state["dailyChecklist"]?[key] as JsonArray)?.OfType<JsonObject>()
                    .FirstOrDefault(item => item["id"]?.ToString() == row.Id);
                if (task is null) throw new InvalidOperationException("ไม่พบรายการเช็กลิสต์");
                task["completed"] = row.Completed;
            }, "อัปเดตเช็กลิสต์แล้ว");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async Task RemoveChecklistTaskAsync(ChecklistRow row)
    {
        try
        {
            await MutateStateAsync(state =>
            {
                var key = BangkokNow().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var list = state["dailyChecklist"]?[key] as JsonArray;
                var item = list?.OfType<JsonObject>().FirstOrDefault(task => task["id"]?.ToString() == row.Id);
                if (item is null) return;
                list!.Remove(item);
            }, "ลบรายการเช็กลิสต์แล้ว");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async Task SaveSettingsAsync()
    {
        if (!int.TryParse(StockAlertInput.Text, out var stockAlert) || stockAlert < 1 || stockAlert > 50)
        {
            ShowError("ระดับแจ้งเตือนต้องอยู่ระหว่าง 1 ถึง 50");
            return;
        }
        try
        {
            await MutateStateAsync(state =>
            {
                state["settings"] ??= new JsonObject();
                state["settings"]!["stockAlert"] = stockAlert;
            }, "บันทึกการตั้งค่าแล้ว");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async Task ClearAccountAsync()
    {
        var confirmation = MessageBox.Show(this,
            "การดำเนินการนี้จะลบสินค้า ยอดขาย งานฟาร์ม ตะกร้า และประวัติในบัญชีบนระบบกลางอย่างถาวร\n\nต้องการดำเนินการต่อหรือไม่?",
            "ยืนยันการล้างข้อมูล",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (confirmation != MessageBoxResult.Yes) return;
        try
        {
            await MutateStateAsync(state =>
            {
                state["products"] = new JsonArray();
                state["sales"] = new JsonArray();
                state["farmServices"] = new JsonArray();
                state["farmOrders"] = new JsonArray();
                state["orders"] = new JsonArray();
                state["upgradeOrders"] = new JsonArray();
                state["cart"] = new JsonArray();
                state["activityLog"] = new JsonArray();
                state["recipes"] = new JsonArray();
                state["dailyChecklist"] = new JsonObject();
                state["settings"] = new JsonObject
                {
                    ["stockAlert"] = 5,
                    ["categories"] = new JsonArray(DefaultCategories.Select(category => (JsonNode?)JsonValue.Create(category)).ToArray()),
                };
            }, "ข้อมูลบัญชีถูกล้างแล้ว");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void ExportBackup()
    {
        if (_state is null) return;
        var dialog = new SaveFileDialog
        {
            FileName = "IGH7021_KingLegacy_Backup.json",
            Filter = "JSON Backup (*.json)|*.json",
            DefaultExt = ".json",
        };
        if (dialog.ShowDialog(this) != true) return;
        var backup = new JsonObject
        {
            ["format"] = "igh7021-kinglegacy-backup",
            ["backupVersion"] = 3,
            ["exportedAt"] = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture),
            ["state"] = _state.DeepClone(),
            ["preferences"] = new JsonObject { ["theme"] = "dark", ["language"] = "th" },
            ["account"] = new JsonObject { ["identityProfiles"] = new JsonArray(), ["requiresReverification"] = false },
        };
        File.WriteAllText(dialog.FileName, backup.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(true));
        StatusText.Text = "ส่งออกไฟล์สำรองเรียบร้อย";
    }

    private async Task ImportBackupAsync()
    {
        var dialog = new OpenFileDialog { Filter = "JSON Backup (*.json)|*.json", CheckFileExists = true };
        if (dialog.ShowDialog(this) != true) return;
        JsonObject imported;
        try
        {
            imported = JsonNode.Parse(await File.ReadAllTextAsync(dialog.FileName)) as JsonObject
                ?? throw new InvalidOperationException("รูปแบบไฟล์ไม่ถูกต้อง");
            if (imported["state"] is JsonObject backupState) imported = (JsonObject)backupState.DeepClone();
            if (imported["products"] is not JsonArray || imported["sales"] is not JsonArray || imported["settings"] is not JsonObject)
                throw new InvalidOperationException("ไฟล์สำรองต้องมี products, sales และ settings");
        }
        catch (Exception ex) { ShowError($"อ่านไฟล์สำรองไม่ได้: {ex.Message}"); return; }

        if (MessageBox.Show(this, "นำข้อมูลจากไฟล์สำรองมาแทนข้อมูลบัญชีบนระบบกลางหรือไม่?",
            "ยืนยันการกู้คืนข้อมูล", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        try
        {
            await _api.SaveStateAsync(_token!, imported);
            await RefreshDataAsync();
            StatusText.Text = "กู้คืนข้อมูลสำเร็จ";
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void ExportProductsCsv()
    {
        var header = new[] { "id", "name", "category", "stock", "sold", "remaining", "unitsPerBaht", "description" };
        var rows = _products.Select(product => new[]
        {
            product.Id, product.Name, product.Category, product.Stock.ToString(CultureInfo.InvariantCulture),
            product.Sold.ToString(CultureInfo.InvariantCulture), product.Remaining.ToString(CultureInfo.InvariantCulture),
            product.Rate.ToString(CultureInfo.InvariantCulture), product.Description,
        });
        SaveCsv("IGH7021_Products.csv", header, rows);
    }

    private void ExportSalesCsv()
    {
        var header = new[] { "id", "productName", "deliveryMethod", "quantity", "money", "rate", "date", "note" };
        var rows = _sales.Select(sale => new[]
        {
            sale.Id, sale.Product, sale.Method, sale.Quantity.ToString(CultureInfo.InvariantCulture),
            sale.Money.ToString(CultureInfo.InvariantCulture), sale.Rate.ToString(CultureInfo.InvariantCulture),
            sale.LocalDate.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), sale.Note,
        });
        SaveCsv("IGH7021_Sales.csv", header, rows);
    }

    private void SaveCsv(string filename, IReadOnlyList<string> header, IEnumerable<string[]> rows)
    {
        var dialog = new SaveFileDialog { FileName = filename, Filter = "CSV (*.csv)|*.csv", DefaultExt = ".csv" };
        if (dialog.ShowDialog(this) != true) return;
        var content = new StringBuilder().AppendLine(string.Join(",", header.Select(CsvEscape)));
        foreach (var row in rows) content.AppendLine(string.Join(",", row.Select(CsvEscape)));
        File.WriteAllText(dialog.FileName, content.ToString(), new UTF8Encoding(true));
        StatusText.Text = $"ส่งออก {filename} สำเร็จ";
    }

    private async Task LoadAdminAsync()
    {
        if (!_admin || _token is null) return;
        try
        {
            var keys = await _api.GetAdminKeysAsync(_token);
            AdminKeysGrid.ItemsSource = keys.OfType<JsonObject>().Select(key => new AdminKeyRow(
                key["user"]?.ToString() ?? "—",
                key["admin"]?.GetValue<bool>() == true ? "Admin" : key["permanent"]?.GetValue<bool>() == true ? "ถาวร" : "จำกัดเวลา",
                key["archived"]?.GetValue<bool>() == true ? "เก็บถาวร" : key["revoked"]?.GetValue<bool>() == true ? "ถูกเพิกถอน" : "ใช้งานได้",
                key["permanent"]?.GetValue<bool>() == true ? "ไม่จำกัด" :
                    key["waitingForFirstUse"]?.GetValue<bool>() == true ? "รอเริ่มใช้งาน" :
                    $"{Math.Max(0, ReadNumber(key["remainingMs"]) / 3600000)} ชม."))
                .ToList();
            var requests = await _api.GetAdminRequestsAsync(_token);
            AdminInboxGrid.ItemsSource = requests.OfType<JsonObject>().Select(request => new InboxRow(
                request["owner"]?.ToString() ?? "ผู้ใช้",
                request["message"]?.ToString() ?? "",
                FormatDate(request["createdAt"])))
                .ToList();
        }
        catch (Exception ex) { StatusText.Text = $"โหลด Admin ไม่สำเร็จ: {ex.Message}"; }
    }

    private async Task CreateAdminKeyAsync()
    {
        if (!_admin || _token is null) return;
        if (!double.TryParse(NewKeyHoursInput.Text, NumberStyles.Number, CultureInfo.InvariantCulture, out var hours) || hours <= 0)
        {
            ShowError("ระบุอายุคีย์เป็นชั่วโมงที่มากกว่า 0");
            return;
        }
        try
        {
            var key = await _api.CreateAdminKeyAsync(_token, hours, NewKeyPermanent.IsChecked == true, NewKeyAdmin.IsChecked == true);
            var value = key["value"]?.ToString() ?? throw new InvalidOperationException("เซิร์ฟเวอร์ไม่ได้ส่งคีย์กลับมา");
            GeneratedKeyText.Text = $"คีย์ใหม่ (จะแสดงครั้งเดียว): {value}";
            await LoadAdminAsync();
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void ShowPage(string page)
    {
        DashboardView.Visibility = page == "dashboard" ? Visibility.Visible : Visibility.Collapsed;
        ProductsView.Visibility = page == "products" ? Visibility.Visible : Visibility.Collapsed;
        SalesPageView.Visibility = page == "sales" ? Visibility.Visible : Visibility.Collapsed;
        ReportsView.Visibility = page == "reports" ? Visibility.Visible : Visibility.Collapsed;
        SettingsView.Visibility = page == "settings" ? Visibility.Visible : Visibility.Collapsed;
        AdminView.Visibility = page == "admin" && _admin ? Visibility.Visible : Visibility.Collapsed;
        (PageTitle.Text, PageSubtitle.Text) = page switch
        {
            "products" => ("สินค้า / Stock", "จัดการคลังสินค้า งานฟาร์ม สูตรคราฟ และอัปเกรด"),
            "sales" => ("การขาย", "บันทึก Quick Sale และตรวจสอบประวัติการขาย"),
            "reports" => ("สรุปยอดขาย", "รายงานยอดขายและอันดับสินค้า"),
            "settings" => ("ตั้งค่า", "จัดการข้อมูลบัญชีและไฟล์สำรอง"),
            "admin" => ("Admin Control Center", "จัดการคีย์และกล่องข้อความ"),
            _ => ("Dashboard", "King Legacy Stock · ข้อมูลจากบัญชีเดียวกับเว็บไซต์"),
        };
    }

    private void ApplyStockTab(string tab)
    {
        _stockTab = tab;
        ProductsGrid.Visibility = tab == "products" ? Visibility.Visible : Visibility.Collapsed;
        FarmGrid.Visibility = tab == "farming" ? Visibility.Visible : Visibility.Collapsed;
        CraftingGrid.Visibility = tab == "crafting" ? Visibility.Visible : Visibility.Collapsed;
        UpgradeGrid.Visibility = tab == "upgrades" ? Visibility.Visible : Visibility.Collapsed;
        var isProductTab = tab == "products";
        ProductSearch.Visibility = isProductTab ? Visibility.Visible : Visibility.Collapsed;
        EditProductButton.Visibility = isProductTab ? Visibility.Visible : Visibility.Collapsed;
        DeleteProductButton.Visibility = isProductTab ? Visibility.Visible : Visibility.Collapsed;
        RestockButton.Visibility = isProductTab ? Visibility.Visible : Visibility.Collapsed;
        AddProductButton.Visibility = isProductTab ? Visibility.Visible : Visibility.Collapsed;
        AddFarmServiceButton.Visibility = tab == "farming" ? Visibility.Visible : Visibility.Collapsed;
        CreateFarmOrderButton.Visibility = tab == "farming" ? Visibility.Visible : Visibility.Collapsed;
        CraftSelectedButton.Visibility = tab == "crafting" ? Visibility.Visible : Visibility.Collapsed;
        UpgradeOrderButton.Visibility = tab == "upgrades" ? Visibility.Visible : Visibility.Collapsed;
        StockQuantityButtons.Visibility = isProductTab ? Visibility.Visible : Visibility.Collapsed;
        StockSelectionText.Text = tab switch
        {
            "farming" => "แสดงบริการและเรทราคาฟาร์มในบัญชี",
            "crafting" => "สูตรคราฟพร้อมสรุปวัตถุดิบและจำนวนที่คลังทำได้",
            "upgrades" => "ประวัติงานอัปเกรดจากบัญชี",
            _ => "เลือกสินค้าเพื่อจัดการสต็อกและรายการ",
        };
        foreach (var button in FindVisualChildren<Button>(ProductsView))
        {
            if (button.Tag is not string buttonTab) continue;
            button.Background = buttonTab == tab ? Brush("#3A2418") : Brush("#1B2435");
            button.BorderBrush = buttonTab == tab ? Brush("#F97316") : Brush("#2C374B");
        }
    }

    private void BeginProductDialog(ProductRow? current)
    {
        if (current?.IsGamePass == true)
        {
            ShowError("การแก้ไข Game Pass ต้องแยกตั้งค่า Gift/Trade ใช้หน้าเว็บในขณะนี้");
            return;
        }
        var dialog = new Window
        {
            Title = current is null ? "เพิ่มสินค้า" : "แก้ไขสินค้า",
            Width = 480,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = this,
            ResizeMode = ResizeMode.NoResize,
            Background = Brush("#111827"),
            Foreground = Brush("#E8EAF1"),
        };
        var panel = new StackPanel { Margin = new Thickness(22) };
        var name = AddDialogField(panel, "ชื่อสินค้า", current?.Name ?? "");
        var category = new ComboBox { ItemsSource = ReadCategories(_state), SelectedItem = current?.Category ?? DefaultCategories[0], Margin = new Thickness(0, 0, 0, 12) };
        AddDialogLabel(panel, "หมวดหมู่");
        panel.Children.Add(category);
        var stock = AddDialogField(panel, "จำนวนสต็อก", (current?.Stock ?? 0).ToString(CultureInfo.InvariantCulture));
        var rate = AddDialogField(panel, "จำนวนชิ้นต่อ 1 บาท", (current?.Rate ?? 1).ToString(CultureInfo.InvariantCulture));
        var rarity = new ComboBox
        {
            ItemsSource = new[] { "none", "common", "uncommon", "rare", "epic", "legendary", "mythical", "limited" },
            SelectedItem = current?.Rarity ?? "none",
            Margin = new Thickness(0, 0, 0, 12),
        };
        AddDialogLabel(panel, "ความหายาก");
        panel.Children.Add(rarity);
        var description = AddDialogField(panel, "รายละเอียด", current?.Description ?? "");
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { Content = "ยกเลิก", Margin = new Thickness(0, 4, 8, 0) };
        var save = new Button { Content = "บันทึก", Background = Brush("#E85D0F"), BorderBrush = Brush("#E85D0F"), Margin = new Thickness(0, 4, 0, 0) };
        cancel.Click += (_, _) => dialog.DialogResult = false;
        save.Click += (_, _) =>
        {
            if (!decimal.TryParse(stock.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var stockValue)
                || !decimal.TryParse(rate.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var rateValue))
            {
                ShowError("จำนวนสต็อกและเรทต้องเป็นตัวเลข");
                return;
            }
            dialog.Tag = new ProductDraft(name.Text.Trim(), category.SelectedItem?.ToString() ?? DefaultCategories[0],
                stockValue, rateValue, rarity.SelectedItem?.ToString() ?? "none", description.Text.Trim());
            dialog.DialogResult = true;
        };
        buttons.Children.Add(cancel);
        buttons.Children.Add(save);
        panel.Children.Add(buttons);
        dialog.Content = panel;
        if (dialog.ShowDialog() != true || dialog.Tag is not ProductDraft draft) return;
        _ = SaveProductFromDialogAsync(draft, current?.Id);
    }

    private async Task SaveProductFromDialogAsync(ProductDraft draft, string? id)
    {
        try { await SaveProductAsync(draft, id); }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private static TextBox AddDialogField(Panel panel, string label, string value)
    {
        AddDialogLabel(panel, label);
        var input = new TextBox { Text = value, Margin = new Thickness(0, 0, 0, 12) };
        panel.Children.Add(input);
        return input;
    }

    private static void AddDialogLabel(Panel panel, string label) =>
        panel.Children.Add(new TextBlock { Text = label, Foreground = Brush("#AAB4C8"), Margin = new Thickness(0, 0, 0, 5) });

    private static int? PromptNumber(string title, string prompt, int defaultValue)
    {
        var dialog = new Window { Title = title, Width = 360, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize, Background = Brush("#111827"), Foreground = Brush("#E8EAF1") };
        var panel = new StackPanel { Margin = new Thickness(18) };
        panel.Children.Add(new TextBlock { Text = prompt, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) });
        var input = new TextBox { Text = defaultValue.ToString(CultureInfo.InvariantCulture), Margin = new Thickness(0, 0, 0, 12) };
        panel.Children.Add(input);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { Content = "ยกเลิก", Margin = new Thickness(0, 0, 8, 0) };
        var accept = new Button { Content = "ตกลง", Background = Brush("#E85D0F"), BorderBrush = Brush("#E85D0F") };
        cancel.Click += (_, _) => dialog.DialogResult = false;
        accept.Click += (_, _) =>
        {
            if (!int.TryParse(input.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var amount) || amount <= 0)
            {
                MessageBox.Show(dialog, "จำนวนต้องเป็นจำนวนเต็มที่มากกว่า 0", title, MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            dialog.Tag = amount;
            dialog.DialogResult = true;
        };
        buttons.Children.Add(cancel);
        buttons.Children.Add(accept);
        panel.Children.Add(buttons);
        dialog.Content = panel;
        return dialog.ShowDialog() == true && dialog.Tag is int amountValue ? amountValue : null;
    }

    private void UpdateSuggestedSaleAmount()
    {
        if (SaleProductSelect.SelectedItem is not ProductRow product
            || !decimal.TryParse(SaleQuantityInput.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var quantity))
            return;
        var price = product.Rate <= 0 ? 0 : quantity / product.Rate;
        SaleMoneyInput.Text = decimal.Round(price, 2).ToString("0.##", CultureInfo.CurrentCulture);
    }

    private static JsonObject? FindProduct(JsonObject state, string id) =>
        state["products"]?.AsArray().OfType<JsonObject>().FirstOrDefault(product => product["id"]?.ToString() == id);

    private static void AddActivity(JsonObject state, string type, string action, string name, string detail)
    {
        state["activityLog"] ??= new JsonArray();
        var log = state["activityLog"]!.AsArray();
        log.Insert(0, new JsonObject
        {
            ["id"] = $"activity_{Guid.NewGuid():N}",
            ["type"] = type,
            ["action"] = action,
            ["text"] = $"{action}: {name}",
            ["sub"] = detail,
            ["ts"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
        });
        while (log.Count > 100) log.RemoveAt(log.Count - 1);
    }

    private void SetLoginBusy(bool busy)
    {
        LoginButton.IsEnabled = !busy;
        KeyInput.IsEnabled = !busy;
        if (busy) LoginStatus.Text = "กำลังเชื่อมต่อและโหลดข้อมูล...";
    }

    private void SetMainBusy(bool busy)
    {
        RefreshButton.IsEnabled = !busy;
        ProductsGrid.IsEnabled = !busy;
        SalesView.IsEnabled = !busy;
    }

    private void ShowError(string message)
    {
        StatusText.Text = message;
        MessageBox.Show(this, message, "King Legacy Stock", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private static IEnumerable<JsonObject> ReadObjects(JsonNode? node) =>
        node is JsonArray array ? array.OfType<JsonObject>() : [];

    private static IReadOnlyList<string> ReadCategories(JsonObject? state)
    {
        var categories = state?["settings"]?["categories"]?.AsArray()
            .Select(item => item?.ToString())
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Cast<string>()
            .ToList();
        return categories is { Count: > 0 } ? categories : DefaultCategories;
    }

    private static int GetStockAlert(JsonObject state)
    {
        var value = ReadNumber(state["settings"]?["stockAlert"]);
        return value <= 0 ? 5 : (int)value;
    }

    private static long CalculateCraftable(JsonNode? ingredients, IReadOnlyList<ProductRow> products)
    {
        if (ingredients is not JsonArray list || list.Count == 0) return 0;
        var limits = new List<long>();
        foreach (var pair in list.OfType<JsonArray>())
        {
            if (pair.Count < 2) return 0;
            var materialName = pair[0]?.ToString();
            var amount = ReadDecimal(pair[1]);
            var product = products.FirstOrDefault(item => item.Name.Equals(materialName, StringComparison.OrdinalIgnoreCase));
            if (product is null || amount <= 0) return 0;
            limits.Add((long)Math.Floor(product.Remaining / amount));
        }
        return limits.Count == 0 ? 0 : limits.Min();
    }

    private static string FormatIngredients(JsonNode? ingredients)
    {
        if (ingredients is not JsonArray list) return "—";
        return string.Join(", ", list.OfType<JsonArray>().Where(pair => pair.Count >= 2)
            .Select(pair => $"{pair[0]} × {pair[1]}"));
    }

    private async Task SaveFarmServiceAsync()
    {
        var state = _state ?? throw new InvalidOperationException("ยังไม่มีข้อมูลบัญชี");
        var dialog = CreateFormDialog("เพิ่มบริการฟาร์ม");
        var panel = (StackPanel)dialog.Content;
        var name = AddDialogField(panel, "ชื่อบริการ", "");
        var category = new ComboBox { ItemsSource = ReadCategories(state), SelectedItem = "อื่นๆ", Margin = new Thickness(0, 0, 0, 12) };
        AddDialogLabel(panel, "หมวดหมู่");
        panel.Children.Add(category);
        var pricingMode = new ComboBox { ItemsSource = new[] { "unit", "hour" }, SelectedIndex = 0, Margin = new Thickness(0, 0, 0, 12) };
        AddDialogLabel(panel, "รูปแบบราคา (unit / hour)");
        panel.Children.Add(pricingMode);
        var rateQty = AddDialogField(panel, "จำนวนหน่วยต่อเรท", "1");
        var ratePrice = AddDialogField(panel, "ราคาเรทต่อหน่วย (บาท)", "1");
        var rateHours = AddDialogField(panel, "ชั่วโมงต่อเรท", "1");
        var hourPrice = AddDialogField(panel, "ราคาต่อชั่วโมง (บาท)", "1");
        var description = AddDialogField(panel, "รายละเอียด", "");
        AddDialogButtons(panel, dialog, () =>
        {
            if (string.IsNullOrWhiteSpace(name.Text)
                || !TryPositive(rateQty.Text, out var units)
                || !TryPositive(ratePrice.Text, out var unitPrice)
                || !TryPositive(rateHours.Text, out var hours)
                || !TryPositive(hourPrice.Text, out var hourlyPrice))
                throw new InvalidOperationException("กรุณากรอกชื่อและเรทราคาเป็นตัวเลขมากกว่า 0");
            dialog.Tag = new FarmServiceDraft(name.Text.Trim(), category.SelectedItem?.ToString() ?? "อื่นๆ",
                pricingMode.SelectedItem?.ToString() ?? "unit", units, unitPrice, hours, hourlyPrice, description.Text.Trim());
        });
        if (dialog.ShowDialog() != true || dialog.Tag is not FarmServiceDraft draft) return;
        await MutateStateAsync(latest =>
        {
            var services = EnsureArray(latest, "farmServices");
            services.Insert(0, new JsonObject
            {
                ["id"] = $"farm_{Guid.NewGuid():N}",
                ["name"] = draft.Name,
                ["category"] = draft.Category,
                ["rarity"] = "none",
                ["pricingMode"] = draft.PricingMode,
                ["rateQty"] = draft.RateQty,
                ["ratePrice"] = draft.RatePrice,
                ["rateHours"] = draft.RateHours,
                ["hourPrice"] = draft.HourPrice,
                ["unitsPerBaht"] = draft.PricingMode == "hour" ? 0 : draft.RateQty / draft.RatePrice,
                ["description"] = draft.Description,
                ["image"] = null,
                ["createdAt"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                ["updatedAt"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            });
            AddActivity(latest, "farm", "เพิ่มรายการฟาร์ม", draft.Name,
                draft.PricingMode == "hour" ? $"{FormatBaht(draft.HourPrice)}/ชั่วโมง" : $"{draft.RateQty} หน่วย / {FormatBaht(draft.RatePrice)}");
        }, "เพิ่มบริการฟาร์มแล้ว");
    }

    private async Task SaveFarmOrderAsync()
    {
        var services = ReadObjects(_state?["farmServices"]).ToList();
        if (services.Count == 0) throw new InvalidOperationException("กรุณาเพิ่มบริการฟาร์มก่อน");
        var dialog = CreateFormDialog("บันทึกงานฟาร์ม");
        var panel = (StackPanel)dialog.Content;
        var serviceSelect = new ComboBox
        {
            ItemsSource = services.Select(item => new FarmChoice(item["id"]?.ToString() ?? "", item["name"]?.ToString() ?? "บริการ")).ToList(),
            DisplayMemberPath = nameof(FarmChoice.Name),
            SelectedIndex = 0,
            Margin = new Thickness(0, 0, 0, 12),
        };
        AddDialogLabel(panel, "บริการ");
        panel.Children.Add(serviceSelect);
        var quantity = AddDialogField(panel, "จำนวนหน่วย (กรณีรายชิ้น)", "1");
        var hours = AddDialogField(panel, "จำนวนชั่วโมง (กรณีรายชั่วโมง)", "1");
        var money = AddDialogField(panel, "ยอดรับ (บาท)", "");
        var customer = AddDialogField(panel, "ลูกค้า", "");
        var note = AddDialogField(panel, "หมายเหตุ", "");
        void UpdateAmount()
        {
            if (serviceSelect.SelectedItem is not FarmChoice choice) return;
            var service = services.First(item => item["id"]?.ToString() == choice.Id);
            var hourly = service["pricingMode"]?.ToString() == "hour";
            var amount = hourly
                ? (TryPositive(hours.Text, out var h) ? h : 0) * ReadDecimal(service["hourPrice"] ?? service["ratePrice"])
                : (TryPositive(quantity.Text, out var q) ? q : 0) * ReadDecimal(service["ratePrice"])
                    / Math.Max(0.0001m, ReadDecimal(service["rateQty"] ?? service["unitsPerBaht"]));
            money.Text = amount > 0 ? decimal.Round(amount, 2).ToString("0.##", CultureInfo.CurrentCulture) : "";
        }
        serviceSelect.SelectionChanged += (_, _) => UpdateAmount();
        quantity.TextChanged += (_, _) => UpdateAmount();
        hours.TextChanged += (_, _) => UpdateAmount();
        AddDialogButtons(panel, dialog, () =>
        {
            if (serviceSelect.SelectedItem is not FarmChoice choice
                || !decimal.TryParse(money.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var amount)
                || amount <= 0)
                throw new InvalidOperationException("กรุณาระบุบริการและยอดรับที่ถูกต้อง");
            var service = services.First(item => item["id"]?.ToString() == choice.Id);
            var hourly = service["pricingMode"]?.ToString() == "hour";
            if (!TryPositive(hourly ? hours.Text : quantity.Text, out var count))
                throw new InvalidOperationException("จำนวนงานต้องมากกว่า 0");
            dialog.Tag = new FarmOrderDraft(service, hourly ? 0 : count, hourly ? count : 0, amount, customer.Text.Trim(), note.Text.Trim());
        });
        if (dialog.ShowDialog() != true || dialog.Tag is not FarmOrderDraft draft) return;
        await MutateStateAsync(latest =>
        {
            EnsureArray(latest, "farmOrders").Insert(0, new JsonObject
            {
                ["id"] = $"fo_{Guid.NewGuid():N}",
                ["serviceId"] = draft.Service["id"]?.ToString(),
                ["serviceName"] = draft.Service["name"]?.ToString(),
                ["pricingMode"] = draft.Service["pricingMode"]?.ToString() ?? "unit",
                ["quantity"] = draft.Quantity,
                ["hours"] = draft.Hours,
                ["money"] = decimal.Round(draft.Money, 2),
                ["customer"] = draft.Customer,
                ["note"] = draft.Note,
                ["date"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            });
            AddActivity(latest, "farm", "รับงานฟาร์ม", draft.Service["name"]?.ToString() ?? "บริการ", FormatBaht(draft.Money));
        }, "บันทึกงานฟาร์มแล้ว");
    }

    private async Task CraftSelectedAsync()
    {
        if (CraftingGrid.SelectedItem is not RecipeRow selected)
            throw new InvalidOperationException("เลือกสูตรคราฟก่อน");
        var recipe = ReadObjects(_state?["recipes"]).FirstOrDefault(item => item["name"]?.ToString() == selected.Name)
            ?? throw new InvalidOperationException("ไม่พบสูตรในข้อมูลล่าสุด");
        var output = _products.FirstOrDefault(item => item.Name.Equals(selected.Name, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("ต้องเพิ่มสินค้าผลลัพธ์ลงคลังก่อน");
        var available = CalculateCraftable(recipe["ingredients"], _products);
        var dialog = CreateFormDialog($"คราฟ {selected.Name}");
        var panel = (StackPanel)dialog.Content;
        var quantity = AddDialogField(panel, $"จำนวนชุด (ทำได้ {available})", "1");
        var money = AddDialogField(panel, "ยอดขายรวม (บาท)", "");
        var salePrice = ReadDecimal(recipe["salePrice"]);
        if (salePrice <= 0) salePrice = output.Rate > 0 ? 1m / output.Rate : 0;
        quantity.TextChanged += (_, _) =>
        {
            if (TryPositive(quantity.Text, out var count))
                money.Text = (salePrice * count).ToString("0.##", CultureInfo.CurrentCulture);
        };
        AddDialogButtons(panel, dialog, () =>
        {
            if (!int.TryParse(quantity.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var count)
                || count <= 0 || count > available
                || !decimal.TryParse(money.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var amount)
                || amount < 0)
                throw new InvalidOperationException($"จำนวนต้องเป็น 1 ถึง {available} ชุด และยอดขายต้องถูกต้อง");
            dialog.Tag = new CraftDraft(recipe, output.Id, count, amount);
        });
        if (dialog.ShowDialog() != true || dialog.Tag is not CraftDraft draft) return;
        await MutateStateAsync(latest =>
        {
            var latestRecipe = ReadObjects(latest["recipes"]).FirstOrDefault(item => item["name"]?.ToString() == selected.Name)
                ?? throw new InvalidOperationException("ไม่พบสูตรในข้อมูลล่าสุด");
            var latestOutput = FindProduct(latest, draft.OutputId)
                ?? throw new InvalidOperationException("ไม่พบสินค้าผลลัพธ์ในข้อมูลล่าสุด");
            var materials = GetMaterialRequirements(latestRecipe["ingredients"], draft.Quantity);
            DeductMaterials(latest, materials);
            latestOutput["sold"] = ReadDecimal(latestOutput["sold"]) + draft.Quantity;
            latestOutput["crafted"] = ReadDecimal(latestOutput["crafted"]) + draft.Quantity;
            var note = string.Join(", ", materials.Select(item => $"{item.Name} -{FormatNumber(item.Quantity)}"));
            EnsureArray(latest, "sales").Insert(0, new JsonObject
            {
                ["id"] = $"s_{Guid.NewGuid():N}",
                ["productId"] = draft.OutputId,
                ["productName"] = latestOutput["name"]?.ToString(),
                ["quantity"] = draft.Quantity,
                ["money"] = draft.Money,
                ["rate"] = draft.Money <= 0 ? 0 : (decimal)draft.Quantity / draft.Money,
                ["date"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                ["note"] = $"คราฟ {draft.Quantity} ชุด • หักวัตถุดิบ: {note}",
                ["source"] = "craft",
            });
            AddActivity(latest, "craft", "คราฟสินค้า", latestOutput["name"]?.ToString() ?? selected.Name, $"{draft.Quantity} ชุด");
        }, "คราฟและบันทึกยอดขายแล้ว");
    }

    private async Task SaveUpgradeOrderAsync()
    {
        var candidates = _products.Where(item => item.Category is "ดาบ" or "ของแต่ง").ToList();
        if (candidates.Count == 0) throw new InvalidOperationException("ไม่มีสินค้าในหมวดดาบหรือของแต่ง");
        var dialog = CreateFormDialog("บันทึกงานอัปเกรด");
        var panel = (StackPanel)dialog.Content;
        var productSelect = new ComboBox
        {
            ItemsSource = candidates,
            DisplayMemberPath = nameof(ProductRow.Name),
            SelectedIndex = 0,
            Margin = new Thickness(0, 0, 0, 12),
        };
        AddDialogLabel(panel, "สินค้า");
        panel.Children.Add(productSelect);
        var level = AddDialogField(panel, "ขั้นเป้าหมาย (0 = งานทั่วไป)", "0");
        var quantity = AddDialogField(panel, "จำนวนงาน", "1");
        var money = AddDialogField(panel, "ยอดรับรวม (บาท)", "");
        var customer = AddDialogField(panel, "ลูกค้า", "");
        var note = AddDialogField(panel, "หมายเหตุ", "");
        AddDialogButtons(panel, dialog, () =>
        {
            if (productSelect.SelectedItem is not ProductRow product
                || !int.TryParse(level.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var targetLevel)
                || targetLevel < 0
                || !int.TryParse(quantity.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var count)
                || count <= 0
                || !decimal.TryParse(money.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var amount)
                || amount < 0)
                throw new InvalidOperationException("กรุณากรอกสินค้า ขั้น จำนวน และยอดรับให้ถูกต้อง");
            var latestProduct = FindProduct(_state!, product.Id);
            var stepsCount = (latestProduct?["upgradeSteps"] as JsonArray)?.Count ?? 0;
            if (targetLevel > stepsCount) throw new InvalidOperationException($"สินค้ามีสูตรอัปเกรดได้สูงสุด {stepsCount} ขั้น");
            dialog.Tag = new UpgradeDraft(product.Id, product.Name, targetLevel, count, amount, customer.Text.Trim(), note.Text.Trim());
        });
        if (dialog.ShowDialog() != true || dialog.Tag is not UpgradeDraft draft) return;
        await MutateStateAsync(latest =>
        {
            var product = FindProduct(latest, draft.ProductId) ?? throw new InvalidOperationException("ไม่พบสินค้าในข้อมูลล่าสุด");
            var materials = GetUpgradeRequirements(product["upgradeSteps"], draft.Level, draft.Quantity);
            DeductMaterials(latest, materials);
            EnsureArray(latest, "upgradeOrders").Insert(0, new JsonObject
            {
                ["id"] = $"upgrade_{Guid.NewGuid():N}",
                ["productId"] = draft.ProductId,
                ["productName"] = product["name"]?.ToString(),
                ["upgradeLevel"] = draft.Level,
                ["quantity"] = draft.Quantity,
                ["unitPrice"] = draft.Quantity == 0 ? 0 : draft.Money / draft.Quantity,
                ["money"] = draft.Money,
                ["customer"] = draft.Customer,
                ["note"] = draft.Note,
                ["date"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                ["materials"] = new JsonArray(materials.Select(item => (JsonNode)new JsonObject
                {
                    ["name"] = item.Name,
                    ["quantity"] = item.Quantity,
                }).ToArray()),
            });
            AddActivity(latest, "upgrade", "บันทึกงานอัปเกรด", draft.ProductName, $"{draft.Quantity} งาน · ขั้น {draft.Level}");
        }, "บันทึกงานอัปเกรดแล้ว");
    }

    private Window CreateFormDialog(string title)
    {
        var panel = new StackPanel { Margin = new Thickness(22) };
        return new Window
        {
            Title = title,
            Width = 480,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Owner = this,
            ResizeMode = ResizeMode.NoResize,
            Background = Brush("#111827"),
            Foreground = Brush("#E8EAF1"),
            Content = panel,
        };
    }

    private static void AddDialogButtons(Panel panel, Window dialog, Action validate)
    {
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { Content = "ยกเลิก", Margin = new Thickness(0, 4, 8, 0) };
        var save = new Button { Content = "บันทึก", Background = Brush("#E85D0F"), BorderBrush = Brush("#E85D0F"), Margin = new Thickness(0, 4, 0, 0) };
        cancel.Click += (_, _) => dialog.DialogResult = false;
        save.Click += (_, _) =>
        {
            try { validate(); dialog.DialogResult = true; }
            catch (Exception ex) { MessageBox.Show(dialog, ex.Message, dialog.Title, MessageBoxButton.OK, MessageBoxImage.Warning); }
        };
        buttons.Children.Add(cancel);
        buttons.Children.Add(save);
        panel.Children.Add(buttons);
    }

    private static bool TryPositive(string text, out decimal value) =>
        decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out value) && value > 0;

    private static JsonArray EnsureArray(JsonObject state, string property)
    {
        if (state[property] is JsonArray array) return array;
        array = new JsonArray();
        state[property] = array;
        return array;
    }

    private static List<MaterialRequirement> GetMaterialRequirements(JsonNode? ingredients, decimal multiplier)
    {
        var totals = new Dictionary<string, MaterialRequirement>(StringComparer.OrdinalIgnoreCase);
        if (ingredients is not JsonArray list) return [];
        foreach (var pair in list.OfType<JsonArray>())
        {
            if (pair.Count < 2) continue;
            var name = pair[0]?.ToString()?.Trim() ?? "";
            var amount = ReadDecimal(pair[1]) * multiplier;
            if (name.Length == 0 || amount <= 0) continue;
            if (totals.TryGetValue(name, out var current))
                totals[name] = current with { Quantity = current.Quantity + amount };
            else totals[name] = new MaterialRequirement(name, amount);
        }
        return totals.Values.ToList();
    }

    private static List<MaterialRequirement> GetUpgradeRequirements(JsonNode? stepsNode, int level, int quantity)
    {
        if (level == 0) return [];
        if (stepsNode is not JsonArray steps || level > steps.Count)
            throw new InvalidOperationException("ไม่พบสูตรอัปเกรดสำหรับขั้นที่เลือก");
        return GetMaterialRequirements(new JsonArray(steps.Take(level).OfType<JsonObject>()
            .SelectMany(step => (step["ingredients"] as JsonArray ?? []).OfType<JsonArray>()
                .Where(pair => pair.Count >= 2).Select(pair => (JsonNode)new JsonArray(pair[0]?.DeepClone(), pair[1]?.DeepClone())))
            .ToArray()), quantity);
    }

    private static void DeductMaterials(JsonObject state, IReadOnlyList<MaterialRequirement> materials)
    {
        foreach (var material in materials)
        {
            var product = ReadObjects(state["products"]).FirstOrDefault(item =>
                string.Equals(item["name"]?.ToString(), material.Name, StringComparison.OrdinalIgnoreCase));
            if (product is null) throw new InvalidOperationException($"ไม่พบวัตถุดิบ “{material.Name}” ในคลัง");
            var stock = ReadDecimal(product["stock"]);
            var sold = ReadDecimal(product["sold"]);
            var remaining = Math.Max(0, stock - sold);
            if (remaining < material.Quantity)
                throw new InvalidOperationException($"วัตถุดิบ “{material.Name}” ไม่พอ (มี {FormatNumber(remaining)} ต้องใช้ {FormatNumber(material.Quantity)})");
        }
        foreach (var material in materials)
        {
            var product = ReadObjects(state["products"]).First(item =>
                string.Equals(item["name"]?.ToString(), material.Name, StringComparison.OrdinalIgnoreCase));
            product["stock"] = ReadDecimal(product["stock"]) - material.Quantity;
        }
    }

    private static string CsvEscape(string value) =>
        value.Contains(',') || value.Contains('"') || value.Contains('\n')
            ? $"\"{value.Replace("\"", "\"\"")}\""
            : value;

    internal static decimal ReadDecimal(JsonNode? value)
    {
        if (value is not JsonValue jsonValue) return 0;
        if (jsonValue.TryGetValue<decimal>(out var decimalValue)) return decimalValue;
        if (jsonValue.TryGetValue<double>(out var doubleValue) && double.IsFinite(doubleValue)) return (decimal)doubleValue;
        if (jsonValue.TryGetValue<long>(out var longValue)) return longValue;
        return decimal.TryParse(value.ToString(), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0;
    }

    private static long ReadNumber(JsonNode? value) => (long)ReadDecimal(value);

    internal static long Timestamp(JsonNode? value)
    {
        if (value is JsonValue jsonValue && jsonValue.TryGetValue<long>(out var integer)) return integer;
        if (value is JsonValue number && number.TryGetValue<double>(out var floating) && double.IsFinite(floating)) return (long)floating;
        if (DateTimeOffset.TryParse(value?.ToString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date))
            return date.ToUnixTimeMilliseconds();
        return 0;
    }

    internal static string DateKey(JsonNode? value)
    {
        var timestamp = Timestamp(value);
        if (timestamp <= 0) return "";
        return DateTimeOffset.FromUnixTimeMilliseconds(timestamp).ToOffset(TimeSpan.FromHours(7)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private static string FormatDate(JsonNode? value)
    {
        var timestamp = Timestamp(value);
        return timestamp <= 0 ? "—" : DateTimeOffset.FromUnixTimeMilliseconds(timestamp)
            .ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy HH:mm", CultureInfo.GetCultureInfo("th-TH"));
    }

    private static string FormatShortTime(JsonNode? value)
    {
        var timestamp = Timestamp(value);
        return timestamp <= 0 ? "—" : DateTimeOffset.FromUnixTimeMilliseconds(timestamp)
            .ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM HH:mm", CultureInfo.GetCultureInfo("th-TH"));
    }

    private static string FormatNumber(decimal value) => value.ToString("N2", CultureInfo.GetCultureInfo("th-TH")).TrimEnd('0').TrimEnd('.');
    private static string FormatBaht(decimal value) => $"฿{value.ToString("N2", CultureInfo.GetCultureInfo("th-TH"))}";
    private static DateTime BangkokNow() => TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, BangkokTimeZone).DateTime;
    private static TimeZoneInfo FindBangkokTimeZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.Utc; }
    }

    private static SolidColorBrush Brush(string color) => new((Color)ColorConverter.ConvertFromString(color));

    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject root) where T : DependencyObject
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            var child = VisualTreeHelper.GetChild(root, index);
            if (child is T typed) yield return typed;
            foreach (var descendant in FindVisualChildren<T>(child)) yield return descendant;
        }
    }

    private void DashboardNav_OnClick(object sender, RoutedEventArgs e) => ShowPage("dashboard");
    private void ProductsNav_OnClick(object sender, RoutedEventArgs e) => ShowPage("products");
    private void SalesNav_OnClick(object sender, RoutedEventArgs e) => ShowPage("sales");
    private void ReportsNav_OnClick(object sender, RoutedEventArgs e) => ShowPage("reports");
    private void SettingsNav_OnClick(object sender, RoutedEventArgs e) => ShowPage("settings");
    private async void AdminNav_OnClick(object sender, RoutedEventArgs e)
    {
        if (!_admin) return;
        ShowPage("admin");
        await LoadAdminAsync();
    }

    private async void RefreshButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (_isSyncing || _isSaving) return;
        _isSyncing = true;
        SetMainBusy(true);
        try { await RefreshDataAsync(); if (_admin) await LoadAdminAsync(); }
        catch (Exception ex) { StatusText.Text = ex.Message; }
        finally { SetMainBusy(false); _isSyncing = false; }
    }

    private void StockTab_OnClick(object sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is string tab) ApplyStockTab(tab);
    }

    private async void AddFarmService_OnClick(object sender, RoutedEventArgs e)
    {
        try { await SaveFarmServiceAsync(); }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void CreateFarmOrder_OnClick(object sender, RoutedEventArgs e)
    {
        try { await SaveFarmOrderAsync(); }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void CraftSelected_OnClick(object sender, RoutedEventArgs e)
    {
        try { await CraftSelectedAsync(); }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void UpgradeOrder_OnClick(object sender, RoutedEventArgs e)
    {
        try { await SaveUpgradeOrderAsync(); }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void IncreaseStock_OnClick(object sender, RoutedEventArgs e) => await AdjustStockAsync(1);
    private async void DecreaseStock_OnClick(object sender, RoutedEventArgs e) => await AdjustStockAsync(-1);
    private async void Restock_OnClick(object sender, RoutedEventArgs e) => await RestockAsync();
    private void ProductSearch_OnTextChanged(object sender, TextChangedEventArgs e)
    {
        if (ProductsGrid is not null) ProductsGrid.ItemsSource = FilterProducts();
    }

    private void ProductsGrid_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ProductsGrid.SelectedItem is ProductRow selected)
            StockSelectionText.Text = $"{selected.Name} · คงเหลือ {FormatNumber(selected.Remaining)} · ขายแล้ว {FormatNumber(selected.Sold)}";
    }

    private void AddProduct_OnClick(object sender, RoutedEventArgs e) => BeginProductDialog(null);
    private void EditProduct_OnClick(object sender, RoutedEventArgs e) =>
        BeginProductDialog(ProductsGrid.SelectedItem as ProductRow);

    private async void DeleteProduct_OnClick(object sender, RoutedEventArgs e)
    {
        if (ProductsGrid.SelectedItem is not ProductRow selected) return;
        if (MessageBox.Show(this, $"ลบสินค้า “{selected.Name}” หรือไม่?", "ยืนยันการลบ",
            MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        try
        {
            await MutateStateAsync(state =>
            {
                var products = state["products"]?.AsArray() ?? throw new InvalidOperationException("ไม่พบรายการสินค้า");
                var item = products.OfType<JsonObject>().FirstOrDefault(product => product["id"]?.ToString() == selected.Id);
                if (item is null) throw new InvalidOperationException("ไม่พบสินค้าในข้อมูลล่าสุด");
                products.Remove(item);
                AddActivity(state, "product", "ลบสินค้า", selected.Name, "");
            }, $"ลบสินค้า “{selected.Name}” แล้ว");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void RecordSale_OnClick(object sender, RoutedEventArgs e) => await RecordSaleAsync();
    private void SaleProductSelect_OnChanged(object sender, SelectionChangedEventArgs e) => UpdateSuggestedSaleAmount();
    private void SalesDateFilter_OnChanged(object sender, SelectionChangedEventArgs e)
    {
        if (IsLoaded) RefreshSalesView();
    }
    private void ClearSalesDates_OnClick(object sender, RoutedEventArgs e)
    {
        SalesFromDate.SelectedDate = null;
        SalesToDate.SelectedDate = null;
        RefreshSalesView();
    }
    private async void AddChecklist_OnClick(object sender, RoutedEventArgs e) => await AddChecklistTaskAsync();
    private async void RemoveChecklist_OnClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is ChecklistRow row) await RemoveChecklistTaskAsync(row);
    }
    private async void SaveSettings_OnClick(object sender, RoutedEventArgs e) => await SaveSettingsAsync();
    private void ExportBackup_OnClick(object sender, RoutedEventArgs e) => ExportBackup();
    private async void ImportBackup_OnClick(object sender, RoutedEventArgs e) => await ImportBackupAsync();
    private void ExportProductsCsv_OnClick(object sender, RoutedEventArgs e) => ExportProductsCsv();
    private void ExportSalesCsv_OnClick(object sender, RoutedEventArgs e) => ExportSalesCsv();
    private async void ClearAccount_OnClick(object sender, RoutedEventArgs e) => await ClearAccountAsync();
    private async void CreateKey_OnClick(object sender, RoutedEventArgs e) => await CreateAdminKeyAsync();
    private async void LoadAdmin_OnClick(object sender, RoutedEventArgs e) => await LoadAdminAsync();

    private void LogoutButton_OnClick(object sender, RoutedEventArgs e)
    {
        _token = null;
        _state = null;
        _syncTimer.Stop();
        _products.Clear();
        _sales.Clear();
        KeyInput.Clear();
        LoginStatus.Text = "ใช้ Access Key เดิมเพื่อโหลดข้อมูลบัญชีจากเว็บ";
        AppPanel.Visibility = Visibility.Collapsed;
        LoginPanel.Visibility = Visibility.Visible;
    }

    protected override void OnClosed(EventArgs e)
    {
        _syncTimer.Stop();
        _api.Dispose();
        base.OnClosed(e);
    }
}

internal sealed record ProductRow(string Id, string Name, string Category, decimal Stock, decimal Sold, decimal Rate, string Rarity, string Description,
    bool IsGamePass, decimal GiftRemaining, decimal TradeRemaining, bool GiftUnlimited, bool TradeUnlimited)
{
    public decimal Remaining => IsGamePass
        ? GiftRemaining + TradeRemaining
        : Math.Max(0, Stock - Sold);
    public string Status => Remaining <= 0 ? "หมด" : Remaining <= 5 ? "ใกล้หมด" : "มีสินค้า";
    public string RateLabel => Rate.ToString("N2", CultureInfo.GetCultureInfo("th-TH"));

    public static ProductRow FromJson(JsonObject item)
    {
        var gamePass = item["category"]?.ToString() == "Game Pass";
        var gift = item["gamePass"]?["gift"] as JsonObject;
        var trade = item["gamePass"]?["trade"] as JsonObject;
        var giftUnlimited = gift?["stock"] is null && gift is not null;
        var tradeUnlimited = trade?["stock"] is null && trade is not null;
        var legacyStock = MainWindow.ReadDecimal(item["stock"]);
        var legacySold = MainWindow.ReadDecimal(item["sold"]);
        var rawRate = MainWindow.ReadDecimal(item["unitsPerBaht"]);
        return new ProductRow(
            item["id"]?.ToString() ?? "",
            item["name"]?.ToString() ?? "ไม่ระบุชื่อ",
            item["category"]?.ToString() ?? "อื่นๆ",
            legacyStock,
            legacySold,
            rawRate > 0 ? rawRate : 1,
            item["rarity"]?.ToString() ?? "none",
            item["description"]?.ToString() ?? "",
            gamePass,
            gift is null ? Math.Max(0, legacyStock - legacySold) : giftUnlimited ? 0 : Math.Max(0, MainWindow.ReadDecimal(gift["stock"]) - MainWindow.ReadDecimal(gift["sold"])),
            trade is null ? 0 : tradeUnlimited ? 0 : Math.Max(0, MainWindow.ReadDecimal(trade["stock"]) - MainWindow.ReadDecimal(trade["sold"])),
            giftUnlimited,
            tradeUnlimited);
    }
}

internal sealed record SaleRow(string Id, string Product, decimal Quantity, decimal Money, decimal Rate, long Timestamp, string Method, string Note)
{
    public string ProductName => Product;
    public DateTime LocalDate => DateTimeOffset.FromUnixTimeMilliseconds(Math.Max(0, Timestamp)).ToOffset(TimeSpan.FromHours(7)).DateTime;
    public string Date => Timestamp <= 0 ? "—" : LocalDate.ToString("dd/MM/yyyy HH:mm", CultureInfo.GetCultureInfo("th-TH"));
    public string QuantityText => Quantity.ToString("N0.##", CultureInfo.GetCultureInfo("th-TH"));
    public string Amount => $"฿{Money.ToString("N2", CultureInfo.GetCultureInfo("th-TH"))}";

    public static SaleRow FromJson(JsonObject item) => new(
        item["id"]?.ToString() ?? "",
        item["productName"]?.ToString() ?? "สินค้า",
        MainWindow.ReadDecimal(item["quantity"]),
        MainWindow.ReadDecimal(item["money"]),
        MainWindow.ReadDecimal(item["rate"]),
        MainWindow.Timestamp(item["date"]),
        item["deliveryMethod"]?.ToString() ?? "",
        item["note"]?.ToString() ?? "");
}

internal sealed class ChecklistRow : INotifyPropertyChanged
{
    private bool _completed;
    public string Id { get; }
    public string Text { get; }
    public string Time { get; }
    public Action<ChecklistRow>? CompletedChanged { get; set; }

    public bool Completed
    {
        get => _completed;
        set
        {
            if (_completed == value) return;
            _completed = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Completed)));
            CompletedChanged?.Invoke(this);
        }
    }

    public ChecklistRow(string id, string text, bool completed, string time)
    {
        Id = id;
        Text = text;
        Time = time;
        _completed = completed;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

internal sealed record BestSellerRow(string Name, string Quantity, string Amount, decimal SortQuantity);
internal sealed record ActivityRow(string Text, string Detail, string Time, long SortTimestamp);
internal sealed record FarmRow(string Id, string Name, string Category, string Rate, string Mode);
internal sealed record RecipeRow(string Name, string Ingredients, long Available);
internal sealed record UpgradeRow(string Name, string Level, string Quantity, string Amount, string Date);
internal sealed record DailyReportRow(string Date, string Count, string Amount);
internal sealed record AdminKeyRow(string User, string Type, string Status, string Remaining);
internal sealed record InboxRow(string Owner, string Message, string Date);
internal sealed record ProductDraft(string Name, string Category, decimal Stock, decimal Rate, string Rarity, string Description);
internal sealed record FarmChoice(string Id, string Name);
internal sealed record FarmServiceDraft(string Name, string Category, string PricingMode, decimal RateQty, decimal RatePrice,
    decimal RateHours, decimal HourPrice, string Description);
internal sealed record FarmOrderDraft(JsonObject Service, decimal Quantity, decimal Hours, decimal Money, string Customer, string Note);
internal sealed record CraftDraft(JsonObject Recipe, string OutputId, int Quantity, decimal Money);
internal sealed record UpgradeDraft(string ProductId, string ProductName, int Level, int Quantity, decimal Money, string Customer, string Note);
internal sealed record MaterialRequirement(string Name, decimal Quantity);
