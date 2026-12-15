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
                return;
            }

            _isRefreshingStats = true;
            try
            {
                var stats = await Task.Run(() => FetchDashboardStats());

                if (!Dispatcher.HasShutdownStarted)
                {
                    ApplyDashboardStats(stats);
                }
            }
            catch
            {
                if (!Dispatcher.HasShutdownStarted)
                {
                    txt_SystemStatus.Text = "接続確認中";
                    txt_SystemStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B45309"));
                    txt_SystemNotice.Text = "データベース接続状態を確認してください";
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
            public int TodayProcessedCount { get; set; }
        }

        private static DashboardStats FetchDashboardStats()
        {
            DateTime today = DateTime.Today;
            DateTime tomorrow = today.AddDays(1);

            using var context = new SalesManagementContext();

            int clientCount = context.MClients.AsNoTracking().Count(x => x.ClFlag == 0);
            int productCount = context.MProducts.AsNoTracking().Count(x => x.PrFlag == 0);
            int lowStockCount = context.TStocks
                .AsNoTracking()
                .Include(s => s.Pr)
                .Count(s => s.StFlag == 0 && s.Pr.PrFlag == 0 && s.StQuantity <= s.Pr.PrSafetyStock);
            int employeeCount = context.MEmployees.AsNoTracking().Count(x => x.EmFlag == 0);

            int pendingOrderCount = context.TOrders.AsNoTracking()
                .Count(x => x.OrFlag == 0 && (x.OrStateFlag == null || x.OrStateFlag == 0));
            int pendingChumonCount = context.TChumons.AsNoTracking()
                .Count(x => x.ChFlag == 0 && (x.ChStateFlag == null || x.ChStateFlag == 0));
            int pendingSyukkoCount = context.TSyukkos.AsNoTracking()
                .Count(x => x.SyFlag == 0 && (x.SyStateFlag == null || x.SyStateFlag == 0));
            int pendingArrivalCount = context.TArrivals.AsNoTracking()
                .Count(x => x.ArFlag == 0 && (x.ArStateFlag == null || x.ArStateFlag == 0));
            int pendingShipmentCount = context.TShipments.AsNoTracking()
                .Count(x => x.ShFlag == 0 && (x.ShStateFlag == null || x.ShStateFlag == 0));
            int todayShipmentCount = context.TShipments.AsNoTracking()
                .Count(x => x.ShFlag == 0 && x.ShFinishDate != null && x.ShFinishDate >= today && x.ShFinishDate < tomorrow);

            int todaySaleCount = context.TSales.AsNoTracking()
                .Count(x => x.SaFlag == 0 && x.SaDate >= today && x.SaDate < tomorrow);
            int totalSaleCount = context.TSales.AsNoTracking()
                .Count(x => x.SaFlag == 0);

            int pendingHattyuCount = context.THattyus.AsNoTracking()
                .Count(x => x.HaFlag == 0 && (x.WaWarehouseFlag == null || x.WaWarehouseFlag == 0));
            int pendingWarehousingCount = context.TWarehousings.AsNoTracking()
                .Count(x => x.WaFlag == 0 && (x.WaShelfFlag == null || x.WaShelfFlag == 0));
            int todayWarehousingCount = context.TWarehousings.AsNoTracking()
                .Count(x => x.WaFlag == 0 && x.WaDate != null && x.WaDate >= today && x.WaDate < tomorrow);

            int todayOrders = context.TOrders.AsNoTracking()
                .Count(x => x.OrFlag == 0 && x.OrDate >= today && x.OrDate < tomorrow);
            int todayChumon = context.TChumons.AsNoTracking()
                .Count(x => x.ChFlag == 0 && x.ChDate != null && x.ChDate >= today && x.ChDate < tomorrow);
            int todaySyukko = context.TSyukkos.AsNoTracking()
                .Count(x => x.SyFlag == 0 && x.SyDate != null && x.SyDate >= today && x.SyDate < tomorrow);
            int todayArrival = context.TArrivals.AsNoTracking()
                .Count(x => x.ArFlag == 0 && x.ArDate != null && x.ArDate >= today && x.ArDate < tomorrow);

            int todayProcessedCount = todayOrders + todayChumon + todaySyukko + todayArrival + todayShipmentCount + todaySaleCount + todayWarehousingCount;

            return new DashboardStats
            {
                ClientCount = clientCount,
                ProductCount = productCount,
                LowStockCount = lowStockCount,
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
                TodayProcessedCount = todayProcessedCount
            };
        }

        private void ApplyDashboardStats(DashboardStats stats)
        {
            badge_Nav03.Text = $"有効: {stats.ClientCount:N0}件";
            badge_Nav04.Text = $"取扱: {stats.ProductCount:N0}件";

            if (stats.LowStockCount > 0)
            {
                badge_Nav05.Text = $"安全在庫注意 {stats.LowStockCount:N0}件";
                pill_Nav05.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FEF3C7"));
                badge_Nav05.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B45309"));
            }
            else
            {
                badge_Nav05.Text = "在庫点検完了";
                pill_Nav05.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#DBEAFE"));
                badge_Nav05.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1E40AF"));
            }

            badge_Nav06.Text = $"登録: {stats.EmployeeCount:N0}名";
            badge_Nav08.Text = $"未処理 {stats.PendingOrderCount:N0}件";
            badge_Nav09.Text = $"未処理 {stats.PendingChumonCount:N0}件";
            badge_Nav12.Text = $"処理中 {stats.PendingSyukkoCount:N0}件";
            badge_Nav13.Text = $"未確認 {stats.PendingArrivalCount:N0}件";
            badge_Nav14.Text = stats.PendingShipmentCount > 0
                ? $"未出荷 {stats.PendingShipmentCount:N0}件"
                : $"本日 {stats.TodayShipmentCount:N0}件";
            badge_Nav07.Text = stats.TodaySaleCount > 0
                ? $"本日売上 {stats.TodaySaleCount:N0}件"
                : $"登録 {stats.TotalSaleCount:N0}件";
            badge_Nav10.Text = $"未入庫 {stats.PendingHattyuCount:N0}件";
            badge_Nav11.Text = stats.PendingWarehousingCount > 0
                ? $"未棚入 {stats.PendingWarehousingCount:N0}件"
                : $"本日入庫 {stats.TodayWarehousingCount:N0}件";

            int pendingAlerts = stats.PendingOrderCount
                + stats.PendingChumonCount
                + stats.PendingSyukkoCount
                + stats.PendingArrivalCount
                + stats.PendingShipmentCount
                + stats.PendingHattyuCount
                + stats.PendingWarehousingCount;

            txt_TodayProcessedCount.Text = $"{stats.TodayProcessedCount:N0}件";
            txt_PendingAlertCount.Text = $"{pendingAlerts:N0}件";
            txt_PendingAlertCount.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(
                pendingAlerts > 0 ? "#B45309" : "#0F172A"));

            txt_SystemStatus.Text = "正常稼働中";
            txt_SystemStatus.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0F172A"));

            if (stats.LowStockCount > 0)
            {
                txt_SystemNotice.Text = $"定量発注アラート対象商品 {stats.LowStockCount:N0}件あり";
            }
            else if (pendingAlerts > 0)
            {
                txt_SystemNotice.Text = $"未処理伝票 {pendingAlerts:N0}件の確認をお願いします";
            }
            else
            {
                txt_SystemNotice.Text = "現在、未処理・在庫アラートはありません";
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
            UpdateMasterGridColumns(ug_Master, availableWidth);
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
            Button[] allCards = { card_Nav08, card_Nav09, card_Nav12, card_Nav13, card_Nav14, card_Nav07 };
            TextBlock[] arrows = { arrow_Sales1, arrow_Sales2, arrow_Sales3, arrow_Sales4, arrow_Sales5 };

            var visibleCards = allCards.Where(c => c.Visibility == Visibility.Visible).ToList();

            grid_SalesFlow.ColumnDefinitions.Clear();
            grid_SalesFlow.RowDefinitions.Clear();

            foreach (var arrow in arrows)
            {
                arrow.Visibility = Visibility.Collapsed;
            }

            if (visibleCards.Count == 0)
            {
                return;
            }

            bool singleRow = availableWidth >= visibleCards.Count * 145.0 || visibleCards.Count <= 2;
            if (singleRow)
            {
                grid_SalesFlow.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                int colIdx = 0;
                for (int i = 0; i < visibleCards.Count; i++)
                {
                    grid_SalesFlow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    Grid.SetRow(visibleCards[i], 0);
                    Grid.SetColumn(visibleCards[i], colIdx++);

                    if (i < visibleCards.Count - 1 && i < arrows.Length)
                    {
                        grid_SalesFlow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
                        arrows[i].Visibility = Visibility.Visible;
                        Grid.SetRow(arrows[i], 0);
                        Grid.SetColumn(arrows[i], colIdx++);
                    }
                }
                return;
            }

            int cols = Math.Max(1, Math.Min(3, (int)(availableWidth / 190.0)));
            int rows = (int)Math.Ceiling(visibleCards.Count / (double)cols);

            for (int r = 0; r < rows; r++)
            {
                grid_SalesFlow.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }

            for (int c = 0; c < cols; c++)
            {
                grid_SalesFlow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                if (c < cols - 1)
                {
                    grid_SalesFlow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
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

                if (c < cols - 1 && i < visibleCards.Count - 1 && arrowIdx < arrows.Length)
                {
                    arrows[arrowIdx].Visibility = Visibility.Visible;
                    Grid.SetRow(arrows[arrowIdx], r);
                    Grid.SetColumn(arrows[arrowIdx], gridCol + 1);
                    arrowIdx++;
                }
            }
        }

        private void UpdateBottomSectionLayout(double availableWidth)
        {
            grid_BottomSection.ColumnDefinitions.Clear();
            grid_BottomSection.RowDefinitions.Clear();

            var role = RoleHelper.GetUserRole(_loggedInEmployee);
            bool showPurchaseFlow = role == SystemRole.Admin || role == SystemRole.Logistics;

            if (!showPurchaseFlow)
            {
                arrow_Purchase1.Visibility = Visibility.Collapsed;
                grid_BottomSection.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                grid_BottomSection.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                Grid.SetRow(card_DailyStatus, 0);
                Grid.SetColumn(card_DailyStatus, 0);
                Grid.SetColumnSpan(card_DailyStatus, 1);
                return;
            }

            arrow_Purchase1.Visibility = Visibility.Visible;

            if (availableWidth >= 820)
            {
                grid_BottomSection.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                grid_BottomSection.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid_BottomSection.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
                grid_BottomSection.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid_BottomSection.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
                grid_BottomSection.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.15, GridUnitType.Star) });

                Grid.SetRow(card_Nav10, 0);
                Grid.SetColumn(card_Nav10, 0);

                Grid.SetRow(arrow_Purchase1, 0);
                Grid.SetColumn(arrow_Purchase1, 1);

                Grid.SetRow(card_Nav11, 0);
                Grid.SetColumn(card_Nav11, 2);

                Grid.SetRow(card_DailyStatus, 0);
                Grid.SetColumn(card_DailyStatus, 4);
                Grid.SetColumnSpan(card_DailyStatus, 1);
            }
            else
            {
                grid_BottomSection.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                grid_BottomSection.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) });
                grid_BottomSection.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

                grid_BottomSection.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid_BottomSection.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
                grid_BottomSection.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                Grid.SetRow(card_Nav10, 0);
                Grid.SetColumn(card_Nav10, 0);

                Grid.SetRow(arrow_Purchase1, 0);
                Grid.SetColumn(arrow_Purchase1, 1);

                Grid.SetRow(card_Nav11, 0);
                Grid.SetColumn(card_Nav11, 2);

                Grid.SetRow(card_DailyStatus, 2);
                Grid.SetColumn(card_DailyStatus, 0);
                Grid.SetColumnSpan(card_DailyStatus, 3);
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

        private void btn_OpenHelpGuide_Click(object sender, RoutedEventArgs e)
        {
            modal_HelpGuide.Visibility = Visibility.Visible;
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
