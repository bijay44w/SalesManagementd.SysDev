using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.EntityFrameworkCore;

namespace SalesManagement_SysDev
{
    public partial class MainMenu : UserControl
    {
        public event Action<string>? NavigationRequested;

        public void RequestNavigation(string tag)
        {
            NavigationRequested?.Invoke(tag);
        }

        private MEmployee? _loggedInEmployee;
        private bool _isRefreshingStats;
        private bool _refreshPending;
        private DashboardStats? _latestStats;

        public MainMenu()
        {
            InitializeComponent();
            lbl_LogonDate.Text = DateTime.Now.ToString("yyyy/MM/dd HH:mm");
            Loaded += (_, _) =>
            {
                UpdateCardGridColumns();
                RefreshDashboardStats();
            };
            SizeChanged += (_, _) => UpdateCardGridColumns();
        }

        /// <summary>
        /// ログイン社員情報を反映し、役職に応じたメニュー表示を制御する
        /// </summary>
        public void SetEmployeeInfo(MEmployee? employee)
        {
            _loggedInEmployee = employee;

            if (_loggedInEmployee != null)
            {
                lbl_User.Text = _loggedInEmployee.EmName;
                lbl_Store.Text = _loggedInEmployee.So?.SoName ?? $"営業所 #{_loggedInEmployee.SoId}";
                lbl_Role.Text = _loggedInEmployee.Po?.PoName ?? "一般";
            }
            else
            {
                lbl_User.Text = "管理者";
                lbl_Store.Text = "本社営業所";
                lbl_Role.Text = "管理者";
            }

            lbl_LogonDate.Text = DateTime.Now.ToString("yyyy/MM/dd HH:mm");
            ApplyRoleVisibility();
        }

        /// <summary>
        /// データベースから各業務の最新件数・ステータスを取得してカードに表示する
        /// </summary>
        public async void RefreshDashboardStats()
        {
            if (_isRefreshingStats)
            {
                _refreshPending = true;
                return;
            }

            _isRefreshingStats = true;
            try
            {
                do
                {
                    _refreshPending = false;
                    var stats = await Task.Run(() => FetchDashboardStats());
                    _latestStats = stats;

                    if (!Dispatcher.HasShutdownStarted)
                    {
                        ApplyDashboardStats(stats);
                    }
                }
                while (_refreshPending && !Dispatcher.HasShutdownStarted);
            }
            catch
            {
                if (!Dispatcher.HasShutdownStarted)
                {
                    SetTextIfPresent("txt_SystemStatus", "接続確認中", "#B45309");
                    SetTextIfPresent("txt_SystemNotice", "データベース接続状態を確認してください");
                    SetTextIfPresent("txt_LastRefreshed", "更新失敗（DB接続を確認してください）");
                }
            }
            finally
            {
                _isRefreshingStats = false;
            }
        }

        private sealed class DashboardStats
        {
            public int ClientCount { get; set; }
            public int ProductCount { get; set; }
            public int StockCount { get; set; }
            public int LowStockCount { get; set; }
            public int EmployeeCount { get; set; }
            public int PendingOrderCount { get; set; }
            public int PendingChumonCount { get; set; }
            public int PendingSyukkoCount { get; set; }
            public int PendingArrivalCount { get; set; }
            public int PendingShipmentCount { get; set; }
            public int TodayShipmentCount { get; set; }
            public int TodaySaleCount { get; set; }
            public int TotalSaleCount { get; set; }
            public int PendingHattyuCount { get; set; }
            public int PendingWarehousingCount { get; set; }
            public int TodayWarehousingCount { get; set; }
            public int TodayOrdersCount { get; set; }
            public int TodayChumonCount { get; set; }
            public int TodaySyukkoCount { get; set; }
            public int TodayArrivalCount { get; set; }
            public int TodayHattyuCount { get; set; }
            public int TodayProcessedCount { get; set; }
            public DateTime RefreshedAt { get; set; }
            public List<LowStockAlertItem> LowStockItems { get; set; } = new();
        }

        public sealed class LowStockAlertItem
        {
            public int ProductId { get; set; }
            public string ProductName { get; set; } = string.Empty;
            public string MakerName { get; set; } = string.Empty;
            public int CurrentStock { get; set; }
            public int SafetyStock { get; set; }
            public int Shortage { get; set; }
            public string CurrentStockText => $"{CurrentStock:N0} 個";
            public string SafetyStockText => $"{SafetyStock:N0} 個";
            public string ShortageText => $"{Shortage:N0} 個";
        }

        public sealed class WorkflowStatusItem
        {
            public string Tag { get; set; } = string.Empty;
            public string ModuleName { get; set; } = string.Empty;
            public string StatusLabel { get; set; } = string.Empty;
            public string PendingText { get; set; } = string.Empty;
            public string TodayText { get; set; } = string.Empty;
            public Visibility ActionVisibility { get; set; }
        }

        private static DashboardStats FetchDashboardStats()
        {
            DateTime today = DateTime.Today;
            DateTime tomorrow = today.AddDays(1);

            using var context = new SalesManagementContext();

            // 各管理画面の一覧表示条件（非表示フラグ）に合わせて集計
            int clientCount = context.MClients.AsNoTracking().Count(x => x.ClFlag == 0);
            int productCount = context.MProducts.AsNoTracking().Count(x => x.PrFlag == 0);
            int stockCount = context.TStocks.AsNoTracking().Count(s => s.StFlag == 0);

            var lowStockItems = context.TStocks
                .AsNoTracking()
                .Include(s => s.Pr)
                    .ThenInclude(p => p.Ma)
                .Where(s => s.StFlag == 0 && s.Pr.PrFlag == 0 && s.StQuantity < s.Pr.PrSafetyStock)
                .OrderBy(s => s.StQuantity - s.Pr.PrSafetyStock)
                .Select(s => new LowStockAlertItem
                {
                    ProductId = s.PrId,
                    ProductName = s.Pr.PrName,
                    MakerName = s.Pr.Ma != null ? s.Pr.Ma.MaName : "-",
                    CurrentStock = s.StQuantity,
                    SafetyStock = s.Pr.PrSafetyStock,
                    Shortage = s.Pr.PrSafetyStock - s.StQuantity
                })
                .ToList();

            int employeeCount = context.MEmployees.AsNoTracking().Count(x => x.EmFlag != 2);

            int pendingOrderCount = context.TOrders.AsNoTracking()
                .Count(x => x.OrFlag != 2 && (x.OrStateFlag == null || x.OrStateFlag == 0));
            int pendingChumonCount = context.TChumons.AsNoTracking()
                .Count(x => x.ChFlag != 2 && (x.ChStateFlag == null || x.ChStateFlag == 0));
            int pendingSyukkoCount = context.TSyukkos.AsNoTracking()
                .Count(x => x.SyFlag != 2 && (x.SyStateFlag == null || x.SyStateFlag == 0));
            int pendingArrivalCount = context.TArrivals.AsNoTracking()
                .Count(x => x.ArFlag != 2 && (x.ArStateFlag == null || x.ArStateFlag == 0));
            int pendingShipmentCount = context.TShipments.AsNoTracking()
                .Count(x => x.ShFlag != 2 && (x.ShStateFlag == null || x.ShStateFlag == 0));
            int todayShipmentCount = context.TShipments.AsNoTracking()
                .Count(x => x.ShFlag != 2 && x.ShFinishDate != null && x.ShFinishDate >= today && x.ShFinishDate < tomorrow);

            int todaySaleCount = context.TSales.AsNoTracking()
                .Count(x => x.SaFlag != 2 && x.SaDate >= today && x.SaDate < tomorrow);
            int totalSaleCount = context.TSales.AsNoTracking()
                .Count(x => x.SaFlag != 2);

            int pendingHattyuCount = context.THattyus.AsNoTracking()
                .Count(x => x.HaFlag != 2 && (x.WaWarehouseFlag == null || x.WaWarehouseFlag == 0));
            int pendingWarehousingCount = context.TWarehousings.AsNoTracking()
                .Count(x => x.WaFlag != 2 && (x.WaShelfFlag == null || x.WaShelfFlag == 0));
            int todayWarehousingCount = context.TWarehousings.AsNoTracking()
                .Count(x => x.WaFlag != 2 && x.WaDate != null && x.WaDate >= today && x.WaDate < tomorrow);

            int todayOrders = context.TOrders.AsNoTracking()
                .Count(x => x.OrFlag != 2 && x.OrDate >= today && x.OrDate < tomorrow);
            int todayChumon = context.TChumons.AsNoTracking()
                .Count(x => x.ChFlag != 2 && x.ChDate != null && x.ChDate >= today && x.ChDate < tomorrow);
            int todaySyukko = context.TSyukkos.AsNoTracking()
                .Count(x => x.SyFlag != 2 && x.SyDate != null && x.SyDate >= today && x.SyDate < tomorrow);
            int todayArrival = context.TArrivals.AsNoTracking()
                .Count(x => x.ArFlag != 2 && x.ArDate != null && x.ArDate >= today && x.ArDate < tomorrow);
            int todayHattyu = context.THattyus.AsNoTracking()
                .Count(x => x.HaFlag != 2 && x.HaDate >= today && x.HaDate < tomorrow);

            int todayProcessedCount = todayOrders + todayChumon + todaySyukko + todayArrival + todayShipmentCount + todaySaleCount + todayHattyu + todayWarehousingCount;

            return new DashboardStats
            {
                ClientCount = clientCount,
                ProductCount = productCount,
                StockCount = stockCount,
                LowStockCount = lowStockItems.Count,
                EmployeeCount = employeeCount,
                PendingOrderCount = pendingOrderCount,
                PendingChumonCount = pendingChumonCount,
                PendingSyukkoCount = pendingSyukkoCount,
                PendingArrivalCount = pendingArrivalCount,
                PendingShipmentCount = pendingShipmentCount,
                TodayShipmentCount = todayShipmentCount,
                TodaySaleCount = todaySaleCount,
                TotalSaleCount = totalSaleCount,
                PendingHattyuCount = pendingHattyuCount,
                PendingWarehousingCount = pendingWarehousingCount,
                TodayWarehousingCount = todayWarehousingCount,
                TodayOrdersCount = todayOrders,
                TodayChumonCount = todayChumon,
                TodaySyukkoCount = todaySyukko,
                TodayArrivalCount = todayArrival,
                TodayHattyuCount = todayHattyu,
                TodayProcessedCount = todayProcessedCount,
                RefreshedAt = DateTime.Now,
                LowStockItems = lowStockItems
            };
        }

        private void SetTextIfPresent(string name, string text, string? hexColor = null)
        {
            if (FindName(name) is TextBlock tb)
            {
                tb.Text = text;
                if (hexColor != null)
                {
                    tb.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hexColor));
                }
            }
        }

        private void ApplyDashboardStats(DashboardStats stats)
        {
            SetTextIfPresent("badge_Nav03", $"有効: {stats.ClientCount:N0}件");
            SetTextIfPresent("badge_Nav04", $"取扱: {stats.ProductCount:N0}件");

            if (stats.LowStockCount > 0)
            {
                SetTextIfPresent("badge_Nav05", $"安全在庫不足 {stats.LowStockCount:N0}件", "#B45309");
                if (FindName("pill_Nav05") is Border pillLow)
                {
                    pillLow.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FEF3C7"));
                }
            }
            else
            {
                SetTextIfPresent("badge_Nav05", $"在庫: {stats.StockCount:N0}件", "#1E40AF");
                if (FindName("pill_Nav05") is Border pillOk)
                {
                    pillOk.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#DBEAFE"));
                }
            }

            SetTextIfPresent("badge_Nav06", $"登録: {stats.EmployeeCount:N0}名");
            SetTextIfPresent("badge_Nav08", $"未処理 {stats.PendingOrderCount:N0}件");
            SetTextIfPresent("badge_Nav09", $"未処理 {stats.PendingChumonCount:N0}件");
            SetTextIfPresent("badge_Nav12", $"処理中 {stats.PendingSyukkoCount:N0}件");
            SetTextIfPresent("badge_Nav13", $"未確認 {stats.PendingArrivalCount:N0}件");
            SetTextIfPresent("badge_Nav14", stats.PendingShipmentCount > 0
                ? $"未出荷 {stats.PendingShipmentCount:N0}件"
                : $"本日 {stats.TodayShipmentCount:N0}件");
            SetTextIfPresent("badge_Nav07", stats.TodaySaleCount > 0
                ? $"本日売上 {stats.TodaySaleCount:N0}件"
                : $"累計 {stats.TotalSaleCount:N0}件");
            SetTextIfPresent("badge_Nav10", $"未入庫 {stats.PendingHattyuCount:N0}件");
            SetTextIfPresent("badge_Nav11", stats.PendingWarehousingCount > 0
                ? $"未棚入 {stats.PendingWarehousingCount:N0}件"
                : $"本日入庫 {stats.TodayWarehousingCount:N0}件");

            int pendingAlerts = stats.PendingOrderCount
                + stats.PendingChumonCount
                + stats.PendingSyukkoCount
                + stats.PendingArrivalCount
                + stats.PendingShipmentCount
                + stats.PendingHattyuCount
                + stats.PendingWarehousingCount;

            SetTextIfPresent("txt_TodayProcessedCount", $"{stats.TodayProcessedCount:N0}件");
            SetTextIfPresent("txt_PendingAlertCount", $"{pendingAlerts:N0}件", pendingAlerts > 0 ? "#B45309" : "#0F172A");
            SetTextIfPresent("txt_SystemStatus", "正常稼働中", "#15803D");
            SetTextIfPresent("txt_LastRefreshed", $"お知らせ・システム稼働状況（最終更新: {stats.RefreshedAt:HH:mm:ss}）");

            if (stats.LowStockCount > 0)
            {
                SetTextIfPresent("txt_SystemNotice", $"定量発注アラート対象商品 {stats.LowStockCount:N0}件あり");
            }
            else if (pendingAlerts > 0)
            {
                SetTextIfPresent("txt_SystemNotice", $"未処理伝票 {pendingAlerts:N0}件の確認をお願いします");
            }
            else
            {
                SetTextIfPresent("txt_SystemNotice", "現在、未処理・在庫アラートはありません");
            }

            PopulateStatusDetailModal(stats, pendingAlerts);
        }

        private void PopulateStatusDetailModal(DashboardStats stats, int pendingAlerts)
        {
            SetTextIfPresent("detail_txt_LastUpdated", $"最終更新: {stats.RefreshedAt:yyyy/MM/dd HH:mm:ss}");
            SetTextIfPresent("detail_txt_TodayTotal", $"{stats.TodayProcessedCount:N0}件");
            SetTextIfPresent("detail_txt_PendingTotal", $"{pendingAlerts:N0}件");
            SetTextIfPresent("detail_txt_LowStockTotal", $"{stats.LowStockCount:N0}件");

            var rows = new List<WorkflowStatusItem>
            {
                CreateWorkflowRow("08", "受注管理", "未確定受注", stats.PendingOrderCount, stats.TodayOrdersCount),
                CreateWorkflowRow("09", "注文管理", "未確定注文", stats.PendingChumonCount, stats.TodayChumonCount),
                CreateWorkflowRow("12", "出庫管理", "未出庫処理", stats.PendingSyukkoCount, stats.TodaySyukkoCount),
                CreateWorkflowRow("13", "入荷管理", "未検品入荷", stats.PendingArrivalCount, stats.TodayArrivalCount),
                CreateWorkflowRow("14", "出荷管理", "未出荷伝票", stats.PendingShipmentCount, stats.TodayShipmentCount),
                CreateWorkflowRow("07", "売上管理", "本日売上計上", 0, stats.TodaySaleCount, isPendingApplicable: false),
                CreateWorkflowRow("10", "発注管理", "未入庫発注", stats.PendingHattyuCount, stats.TodayHattyuCount),
                CreateWorkflowRow("11", "入庫管理", "未棚入入庫", stats.PendingWarehousingCount, stats.TodayWarehousingCount)
            };

            if (FindName("dg_WorkflowStatus") is DataGrid dgWorkflow)
            {
                dgWorkflow.ItemsSource = rows;
            }

            if (FindName("dg_LowStockAlerts") is DataGrid dgLowStock)
            {
                dgLowStock.ItemsSource = stats.LowStockItems;
            }

            if (FindName("btn_StatusGoInventory") is Button btnInv)
            {
                btnInv.Visibility = RoleHelper.CanAccessModule(_loggedInEmployee, "05")
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }

            if (FindName("btn_StatusGoPurchase") is Button btnPur)
            {
                btnPur.Visibility = RoleHelper.CanAccessModule(_loggedInEmployee, "10")
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }

        private WorkflowStatusItem CreateWorkflowRow(
            string tag,
            string moduleName,
            string statusLabel,
            int pendingCount,
            int todayCount,
            bool isPendingApplicable = true)
        {
            return new WorkflowStatusItem
            {
                Tag = tag,
                ModuleName = moduleName,
                StatusLabel = statusLabel,
                PendingText = isPendingApplicable ? $"{pendingCount:N0}件" : "-",
                TodayText = $"{todayCount:N0}件",
                ActionVisibility = RoleHelper.CanAccessModule(_loggedInEmployee, tag)
                    ? Visibility.Visible
                    : Visibility.Collapsed
            };
        }

        private void OpenStatusDetailModal(int tabIndex)
        {
            if (_latestStats != null)
            {
                int pendingAlerts = _latestStats.PendingOrderCount
                    + _latestStats.PendingChumonCount
                    + _latestStats.PendingSyukkoCount
                    + _latestStats.PendingArrivalCount
                    + _latestStats.PendingShipmentCount
                    + _latestStats.PendingHattyuCount
                    + _latestStats.PendingWarehousingCount;
                PopulateStatusDetailModal(_latestStats, pendingAlerts);
            }

            if (FindName("tab_StatusDetail") is TabControl tabControl
                && tabIndex >= 0
                && tabIndex < tabControl.Items.Count)
            {
                tabControl.SelectedIndex = tabIndex;
            }

            if (FindName("modal_StatusDetail") is Grid modal)
            {
                modal.Visibility = Visibility.Visible;
            }
        }

        private void ApplyRoleVisibility()
        {
            SetCardVisibility(card_Nav03, "03");
            SetCardVisibility(card_Nav04, "04");
            SetCardVisibility(card_Nav05, "05");
            SetCardVisibility(card_Nav06, "06");
            SetCardVisibility(card_Nav07, "07");
            SetCardVisibility(card_Nav08, "08");
            SetCardVisibility(card_Nav09, "09");
            SetCardVisibility(card_Nav10, "10");
            SetCardVisibility(card_Nav11, "11");
            SetCardVisibility(card_Nav12, "12");
            SetCardVisibility(card_Nav13, "13");
            SetCardVisibility(card_Nav14, "14");

            var role = RoleHelper.GetUserRole(_loggedInEmployee);
            bool showPurchaseFlow = role == SystemRole.Admin || role == SystemRole.Logistics;

            if (showPurchaseFlow)
            {
                hdr_PurchaseFlowSection.Text = "■ 発注〜入庫管理 (仕入れ補充フロー)";
                hdr_PurchaseFlowSection.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B45309"));
            }
            else
            {
                hdr_PurchaseFlowSection.Text = "■ 本日の業務ステータス / お知らせ";
                hdr_PurchaseFlowSection.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1E3A8A"));
            }

            UpdateCardGridColumns();
        }

        private void UpdateCardGridColumns()
        {
            double availableWidth = ActualWidth > 0 ? Math.Max(320, ActualWidth - 48) : 1000;
            if (FindName("ug_Master") is System.Windows.Controls.Primitives.UniformGrid ugMaster)
            {
                UpdateMasterGridColumns(ugMaster, availableWidth);
            }
            UpdateSalesFlowLayout(availableWidth);
            UpdateBottomSectionLayout(availableWidth);
        }

        private static void UpdateMasterGridColumns(System.Windows.Controls.Primitives.UniformGrid grid, double availableWidth)
        {
            int visibleCount = 0;
            foreach (UIElement child in grid.Children)
            {
                if (child.Visibility == Visibility.Visible)
                {
                    visibleCount++;
                }
            }

            if (visibleCount <= 1)
            {
                grid.Columns = 1;
                return;
            }

            int maxFitting = Math.Max(1, (int)(availableWidth / 195.0));
            if (visibleCount == 2)
            {
                grid.Columns = maxFitting >= 2 ? 2 : 1;
            }
            else if (visibleCount == 4)
            {
                grid.Columns = maxFitting >= 4 ? 4 : (maxFitting >= 2 ? 2 : 1);
            }
            else
            {
                grid.Columns = Math.Min(visibleCount, maxFitting);
            }
        }

        private void UpdateSalesFlowLayout(double availableWidth)
        {
            if (FindName("grid_SalesFlow") is not Grid gridSalesFlow)
            {
                return;
            }

            Button[] allCards = { card_Nav08, card_Nav09, card_Nav12, card_Nav13, card_Nav14, card_Nav07 };
            TextBlock?[] arrows =
            {
                FindName("arrow_Sales1") as TextBlock,
                FindName("arrow_Sales2") as TextBlock,
                FindName("arrow_Sales3") as TextBlock,
                FindName("arrow_Sales4") as TextBlock,
                FindName("arrow_Sales5") as TextBlock
            };

            var visibleCards = allCards.Where(c => c.Visibility == Visibility.Visible).ToList();

            gridSalesFlow.ColumnDefinitions.Clear();
            gridSalesFlow.RowDefinitions.Clear();

            foreach (var arrow in arrows)
            {
                if (arrow != null) arrow.Visibility = Visibility.Collapsed;
            }

            if (visibleCards.Count == 0)
            {
                return;
            }

            bool singleRow = availableWidth >= visibleCards.Count * 145.0 || visibleCards.Count <= 2;
            if (singleRow)
            {
                gridSalesFlow.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                int colIdx = 0;
                for (int i = 0; i < visibleCards.Count; i++)
                {
                    gridSalesFlow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    Grid.SetRow(visibleCards[i], 0);
                    Grid.SetColumn(visibleCards[i], colIdx++);

                    if (i < visibleCards.Count - 1 && i < arrows.Length && arrows[i] is TextBlock arrow)
                    {
                        gridSalesFlow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
                        arrow.Visibility = Visibility.Visible;
                        Grid.SetRow(arrow, 0);
                        Grid.SetColumn(arrow, colIdx++);
                    }
                }
                return;
            }

            int cols = Math.Max(1, Math.Min(3, (int)(availableWidth / 190.0)));
            int rows = (int)Math.Ceiling(visibleCards.Count / (double)cols);

            for (int r = 0; r < rows; r++)
            {
                gridSalesFlow.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }

            for (int c = 0; c < cols; c++)
            {
                gridSalesFlow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                if (c < cols - 1)
                {
                    gridSalesFlow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
                }
            }

            int arrowIdx = 0;
            for (int i = 0; i < visibleCards.Count; i++)
            {
                int r = i / cols;
                int c = i % cols;
                int gridCol = c * 2;

                Grid.SetRow(visibleCards[i], r);
                Grid.SetColumn(visibleCards[i], gridCol);

                if (c < cols - 1 && i < visibleCards.Count - 1 && arrowIdx < arrows.Length && arrows[arrowIdx] is TextBlock arrow)
                {
                    arrow.Visibility = Visibility.Visible;
                    Grid.SetRow(arrow, r);
                    Grid.SetColumn(arrow, gridCol + 1);
                    arrowIdx++;
                }
            }
        }

        private void UpdateBottomSectionLayout(double availableWidth)
        {
            if (FindName("grid_BottomSection") is not Grid gridBottomSection)
            {
                return;
            }

            var arrowPurchase1 = FindName("arrow_Purchase1") as UIElement;
            var cardDailyStatus = FindName("card_DailyStatus") as UIElement;

            gridBottomSection.ColumnDefinitions.Clear();
            gridBottomSection.RowDefinitions.Clear();

            var role = RoleHelper.GetUserRole(_loggedInEmployee);
            bool showPurchaseFlow = role == SystemRole.Admin || role == SystemRole.Logistics;

            if (!showPurchaseFlow)
            {
                if (arrowPurchase1 != null) arrowPurchase1.Visibility = Visibility.Collapsed;
                gridBottomSection.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                gridBottomSection.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                if (cardDailyStatus != null)
                {
                    Grid.SetRow(cardDailyStatus, 0);
                    Grid.SetColumn(cardDailyStatus, 0);
                    Grid.SetColumnSpan(cardDailyStatus, 1);
                }
                return;
            }

            if (arrowPurchase1 != null) arrowPurchase1.Visibility = Visibility.Visible;

            if (availableWidth >= 820)
            {
                gridBottomSection.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                gridBottomSection.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                gridBottomSection.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
                gridBottomSection.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                gridBottomSection.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
                gridBottomSection.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.15, GridUnitType.Star) });

                Grid.SetRow(card_Nav10, 0);
                Grid.SetColumn(card_Nav10, 0);

                if (arrowPurchase1 != null)
                {
                    Grid.SetRow(arrowPurchase1, 0);
                    Grid.SetColumn(arrowPurchase1, 1);
                }

                Grid.SetRow(card_Nav11, 0);
                Grid.SetColumn(card_Nav11, 2);

                if (cardDailyStatus != null)
                {
                    Grid.SetRow(cardDailyStatus, 0);
                    Grid.SetColumn(cardDailyStatus, 4);
                    Grid.SetColumnSpan(cardDailyStatus, 1);
                }
            }
            else
            {
                gridBottomSection.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                gridBottomSection.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) });
                gridBottomSection.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                gridBottomSection.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                gridBottomSection.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
                gridBottomSection.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                Grid.SetRow(card_Nav10, 0);
                Grid.SetColumn(card_Nav10, 0);

                if (arrowPurchase1 != null)
                {
                    Grid.SetRow(arrowPurchase1, 0);
                    Grid.SetColumn(arrowPurchase1, 1);
                }

                Grid.SetRow(card_Nav11, 0);
                Grid.SetColumn(card_Nav11, 2);

                if (cardDailyStatus != null)
                {
                    Grid.SetRow(cardDailyStatus, 2);
                    Grid.SetColumn(cardDailyStatus, 0);
                    Grid.SetColumnSpan(cardDailyStatus, 3);
                }
            }
        }

        private void SetCardVisibility(Button card, string tag)
        {
            card.Visibility = RoleHelper.CanAccessModule(_loggedInEmployee, tag)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private void NavCard_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string tag)
            {
                RequestNavigation(tag);
            }
        }

        private void btn_RefreshDashboard_Click(object sender, RoutedEventArgs e)
        {
            RefreshDashboardStats();
        }

        private void btn_OpenStatusDetail_Click(object sender, RoutedEventArgs e)
        {
            OpenStatusDetailModal(0);
        }

        private void pnl_TodayProcessed_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            OpenStatusDetailModal(0);
        }

        private void pnl_PendingAlert_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            OpenStatusDetailModal(0);
        }

        private void pnl_SystemNotice_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            int tabIndex = (_latestStats?.LowStockCount ?? 0) > 0 ? 1 : 0;
            OpenStatusDetailModal(tabIndex);
        }

        private void btn_CloseStatusDetail_Click(object sender, RoutedEventArgs e)
        {
            if (FindName("modal_StatusDetail") is Grid modal)
            {
                modal.Visibility = Visibility.Collapsed;
            }
        }

        private void modal_StatusDetail_Backdrop_Click(object sender, MouseButtonEventArgs e)
        {
            if (FindName("modal_StatusDetail") is Grid modal)
            {
                modal.Visibility = Visibility.Collapsed;
            }
        }

        private void btn_StatusRowNavigate_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string tag)
            {
                if (FindName("modal_StatusDetail") is Grid modal)
                {
                    modal.Visibility = Visibility.Collapsed;
                }
                RequestNavigation(tag);
            }
        }

        private void btn_StatusQuickNav_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string tag)
            {
                if (FindName("modal_StatusDetail") is Grid modal)
                {
                    modal.Visibility = Visibility.Collapsed;
                }
                RequestNavigation(tag);
            }
        }

        private void btn_OpenHelpGuide_Click(object sender, RoutedEventArgs e)
        {
            modal_HelpGuide.Visibility = Visibility.Visible;
        }

        private void btn_OpenAiBot_Click(object sender, RoutedEventArgs e)
        {
            RequestNavigation("AI");
        }

        private void btn_CloseHelpGuide_Click(object sender, RoutedEventArgs e)
        {
            modal_HelpGuide.Visibility = Visibility.Collapsed;
        }

        private void modal_HelpGuide_Backdrop_Click(object sender, MouseButtonEventArgs e)
        {
            modal_HelpGuide.Visibility = Visibility.Collapsed;
        }
    }
}
