using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.EntityFrameworkCore;

namespace SalesManagement_SysDev
{
    /// <summary>
    /// 9.0 注文管理画面 (T_Chumon / T_ChumonDetail)
    /// ・注文一覧表示、検索
    /// ・注文非表示 (フラグ 0 -> 2)
    /// ・注文確定 (在庫減算 + T_Syukko 作成 + ChStateFlag 0 -> 1 + EmId 更新)
    /// </summary>
    public partial class OrderManagement : UserControl
    {
        private const int VisibleFlag = 0;
        private const int HiddenFlag = 2;

        private const int UnconfirmedFlag = 0;
        private const int ConfirmedFlag = 1;

        private readonly MEmployee? _loggedInEmployee;
        private OrderManagementRowModel? _selectedOrder;

        public OrderManagement() : this(null)
        {
        }

        public OrderManagement(MEmployee? employee)
        {
            InitializeComponent();
            _loggedInEmployee = employee;
            Loaded += OrderManagement_Loaded;
        }

        private void btn_BackToMainMenu_Click(object sender, RoutedEventArgs e)
        {
            F_Home.ReturnToMainMenu(this);
        }

        private void OrderManagement_Loaded(object sender, RoutedEventArgs e)
        {
            cmb_SearchStatus.SelectedIndex = 0;
            ExecuteSearch();
            UpdateActionButtonsState();
        }

        // =====================================================
        // 9.1 / 9.2 注文一覧表示・検索 (T_Chumon)
        // =====================================================
        private void btn_Search_Click(object sender, RoutedEventArgs e) => ExecuteSearch();

        private void btn_Clear_Click(object sender, RoutedEventArgs e)
        {
            txt_SearchOrderId.Text = string.Empty;
            txt_SearchCustomerName.Text = string.Empty;
            cmb_SearchStatus.SelectedIndex = 0;
            dp_SearchStartDate.SelectedDate = null;
            dp_SearchEndDate.SelectedDate = null;
            chk_IncludeHidden.IsChecked = false;
            ExecuteSearch();
        }

        private void SearchField_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                ExecuteSearch();
            }
        }

        private void cmb_Filter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (IsLoaded) ExecuteSearch();
        }

        private void dp_Filter_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
        {
            if (IsLoaded) ExecuteSearch();
        }

        private void chk_IncludeHidden_Click(object sender, RoutedEventArgs e) => ExecuteSearch();

        private void ExecuteSearch()
        {
            try
            {
                using var context = new SalesManagementContext();

                var query = context.TChumons
                    .AsNoTracking()
                    .Include(c => c.Cl)
                    .Include(c => c.So)
                    .Include(c => c.Em)
                    .Include(c => c.TChumonDetails)
                        .ThenInclude(d => d.Pr)
                    .AsQueryable();

                if (!string.IsNullOrWhiteSpace(txt_SearchOrderId.Text))
                {
                    if (!int.TryParse(txt_SearchOrderId.Text.Trim(), out int chId) || chId <= 0)
                    {
                        MessageBox.Show("注文IDは1以上の整数で入力してください。", "入力エラー", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    query = query.Where(c => c.ChId == chId);
                }

                if (!string.IsNullOrWhiteSpace(txt_SearchCustomerName.Text))
                {
                    string clName = txt_SearchCustomerName.Text.Trim();
                    query = query.Where(c => c.Cl != null && c.Cl.ClName.Contains(clName));
                }

                if (cmb_SearchStatus.SelectedItem is ComboBoxItem statusItem &&
                    int.TryParse(statusItem.Tag?.ToString(), out int statusVal) &&
                    statusVal >= 0)
                {
                    query = query.Where(c => (c.ChStateFlag ?? 0) == statusVal);
                }

                if (dp_SearchStartDate.SelectedDate.HasValue)
                {
                    var from = dp_SearchStartDate.SelectedDate.Value.Date;
                    query = query.Where(c => c.ChDate >= from);
                }

                if (dp_SearchEndDate.SelectedDate.HasValue)
                {
                    var to = dp_SearchEndDate.SelectedDate.Value.Date;
                    query = query.Where(c => c.ChDate <= to);
                }

                if (chk_IncludeHidden.IsChecked != true)
                {
                    query = query.Where(c => c.ChFlag == VisibleFlag);
                }

                var chumons = query
                    .OrderByDescending(c => c.ChDate ?? DateTime.MinValue)
                    .ThenByDescending(c => c.ChId)
                    .ToList();

                var rows = chumons.Select(c =>
                {
                    var details = c.TChumonDetails.ToList();
                    string productName = details.Count == 0
                        ? "（明細なし）"
                        : string.Join("\n", details.Select(d => $"{d.Pr?.PrName ?? $"商品#{d.PrId}"} × {d.ChQuantity}"));
                    int totalQty = details.Sum(d => d.ChQuantity);
                    int stateFlag = c.ChStateFlag ?? UnconfirmedFlag;

                    return new OrderManagementRowModel
                    {
                        ChId = c.ChId,
                        OrId = c.OrId,
                        CustomerName = StringSanitizer.FixMojibake(c.Cl?.ClName) ?? $"顧客 #{c.ClId}",
                        SalesOfficeName = c.So?.SoName ?? $"営業所 #{c.SoId}",
                        EmployeeName = c.Em != null ? (StringSanitizer.FixMojibake(c.Em.EmName) ?? $"社員 #{c.EmId}") : "未確定",
                        ProductName = productName,
                        Quantity = totalQty,
                        OrderDate = c.ChDate,
                        OrderStatusFlag = stateFlag,
                        OrderStatus = stateFlag == ConfirmedFlag ? "確定済" : "未確定",
                        ManagementFlag = c.ChFlag,
                        ChHidden = c.ChHidden ?? string.Empty
                    };
                }).ToList();

                dg_Orders.ItemsSource = rows;
                txt_OrderCount.Text = $"表示件数: {rows.Count} 件";
                _selectedOrder = null;
                UpdateActionButtonsState();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"注文データの取得に失敗しました。\n{ex.Message}", "検索エラー", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void dg_Orders_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            _selectedOrder = dg_Orders.SelectedItem as OrderManagementRowModel;
            UpdateActionButtonsState();
        }

        private void UpdateActionButtonsState()
        {
            bool hasSelection = _selectedOrder != null;
            bool isVisible = hasSelection && _selectedOrder!.ManagementFlag == VisibleFlag;
            bool isUnconfirmed = isVisible && _selectedOrder!.OrderStatusFlag == UnconfirmedFlag;

            btn_Detail.IsEnabled = hasSelection;
            btn_Confirm.IsEnabled = isUnconfirmed;
            btn_Hide.IsEnabled = isVisible;
        }

        // =====================================================
        // 注文詳細表示
        // =====================================================
        private void btn_Detail_Click(object sender, RoutedEventArgs e) => OpenDetailModal();

        private void dg_Orders_MouseDoubleClick(object sender, MouseButtonEventArgs e) => OpenDetailModal();

        private void OpenDetailModal()
        {
            if (_selectedOrder == null)
            {
                MessageBox.Show("詳細を表示する注文を選択してください。", "案内", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var row = _selectedOrder;
            detail_txt_Subheader.Text = $"注文ID: {row.ChId} / 受注ID: {row.OrId}";
            detail_txt_OrderId.Text = $"注文ID: {row.ChId}（受注ID: {row.OrId}）";
            detail_txt_Status.Text = $"{row.OrderStatus} ({row.FlagFormatted})";
            detail_txt_Customer.Text = row.CustomerName;
            detail_txt_OfficeEmployee.Text = $"{row.SalesOfficeName} ｜ {row.EmployeeName}";
            detail_txt_Date.Text = row.OrderDateFormatted;
            detail_txt_Quantity.Text = $"{row.Quantity:N0} 個";

            try
            {
                using var context = new SalesManagementContext();
                var details = context.TChumonDetails
                    .AsNoTracking()
                    .Include(d => d.Pr)
                    .Where(d => d.ChId == row.ChId)
                    .Select(d => new ChumonDetailDisplayModel
                    {
                        ChDetailId = d.ChDetailId,
                        ChId = d.ChId,
                        PrId = d.PrId,
                        PrName = d.Pr != null ? d.Pr.PrName : $"商品ID: {d.PrId}",
                        ChQuantity = d.ChQuantity
                    })
                    .ToList();

                dg_ChumonDetailItems.ItemsSource = details;
                modal_Detail.Visibility = Visibility.Visible;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"注文詳細の取得に失敗しました。\n{ex.Message}", "エラー", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void btn_CloseDetail_Click(object sender, RoutedEventArgs e) => modal_Detail.Visibility = Visibility.Collapsed;

        private void modal_Detail_Backdrop_Click(object sender, MouseButtonEventArgs e) => modal_Detail.Visibility = Visibility.Collapsed;

        // =====================================================
        // 9.3 注文非表示
        // =====================================================
        private void btn_Hide_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedOrder == null)
            {
                MessageBox.Show("非表示にする注文を選択してください。", "確認", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (_selectedOrder.ManagementFlag != VisibleFlag)
            {
                MessageBox.Show("この注文は既に非表示です。", "確認", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            hide_txt_TargetInfo.Text = $"注文ID: {_selectedOrder.ChId} (受注ID: {_selectedOrder.OrId}) / 顧客: {_selectedOrder.CustomerName}";
            hide_txt_Reason.Text = string.IsNullOrWhiteSpace(_selectedOrder.ChHidden) ? "注文取消による非表示設定" : _selectedOrder.ChHidden;
            modal_Hide.Tag = _selectedOrder.ChId;
            modal_Hide.Visibility = Visibility.Visible;
            hide_txt_Reason.Focus();
        }

        private void btn_CancelHide_Click(object sender, RoutedEventArgs e) => modal_Hide.Visibility = Visibility.Collapsed;

        private void modal_Hide_Backdrop_Click(object sender, MouseButtonEventArgs e) => modal_Hide.Visibility = Visibility.Collapsed;

        private void btn_ExecuteHide_Click(object sender, RoutedEventArgs e)
        {
            if (modal_Hide.Tag is not int chId) return;

            try
            {
                using var context = new SalesManagementContext();
                var chumon = context.TChumons.FirstOrDefault(c => c.ChId == chId);
                if (chumon == null)
                {
                    MessageBox.Show("対象の注文が見つかりません。", "エラー", MessageBoxButton.OK, MessageBoxImage.Warning);
                    modal_Hide.Visibility = Visibility.Collapsed;
                    ExecuteSearch();
                    return;
                }

                chumon.ChFlag = HiddenFlag;
                chumon.ChHidden = string.IsNullOrWhiteSpace(hide_txt_Reason.Text)
                    ? "管理者による非表示設定"
                    : hide_txt_Reason.Text.Trim();

                context.SaveChanges();
                modal_Hide.Visibility = Visibility.Collapsed;
                MessageBox.Show($"注文ID: {chId} を非表示に設定しました。", "処理完了", MessageBoxButton.OK, MessageBoxImage.Information);
                ExecuteSearch();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"注文の非表示設定に失敗しました。\n{ex.Message}", "処理エラー", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // =====================================================
        // 9.4 注文確定 (在庫減算 + T_Syukko 作成)
        // =====================================================
        private void btn_Confirm_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedOrder == null)
            {
                MessageBox.Show("確定する注文を選択してください。", "確認", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (_selectedOrder.ManagementFlag != VisibleFlag)
            {
                MessageBox.Show("非表示の注文は確定できません。", "確認", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (_selectedOrder.OrderStatusFlag != UnconfirmedFlag)
            {
                MessageBox.Show("この注文は既に確定されています。", "確認", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var result = MessageBox.Show(
                $"注文ID「{_selectedOrder.ChId}」（受注ID: {_selectedOrder.OrId}）を確定しますか？\n\n" +
                "・注文を受けた商品の在庫数を減算します。\n" +
                "・出庫テーブル (出庫管理) にレコードを作成します。\n" +
                "・注文状態フラグを 1 (確定済) に更新します。",
                "注文確定確認",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                ConfirmChumon(_selectedOrder.ChId);
            }
        }

        private void ConfirmChumon(int chId)
        {
            try
            {
                using var context = new SalesManagementContext();
                using var transaction = context.Database.BeginTransaction(IsolationLevel.Serializable);

                var chumon = context.TChumons
                    .Include(c => c.TChumonDetails)
                    .FirstOrDefault(c => c.ChId == chId);

                if (chumon == null)
                {
                    MessageBox.Show("対象の注文が見つかりません。", "エラー", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if (chumon.ChFlag != VisibleFlag)
                {
                    MessageBox.Show("非表示の注文は確定できません。", "エラー", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if ((chumon.ChStateFlag ?? UnconfirmedFlag) != UnconfirmedFlag)
                {
                    MessageBox.Show("この注文は既に確定されています。", "案内", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                if (chumon.TChumonDetails.Count == 0)
                {
                    MessageBox.Show("注文明細が登録されていません。", "エラー", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // 出庫データの二重登録防止
                if (context.TSyukkos.Any(s => s.OrId == chumon.OrId && s.SyFlag != HiddenFlag))
                {
                    MessageBox.Show("この受注の出庫データは既に登録されています。", "重複確認", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                var groupedDetails = chumon.TChumonDetails
                    .GroupBy(d => d.PrId)
                    .Select(g => new
                    {
                        ProductId = g.Key,
                        Quantity = g.Sum(d => d.ChQuantity)
                    })
                    .ToList();

                // ①-1 全商品の在庫を確認
                foreach (var detail in groupedDetails)
                {
                    if (detail.Quantity <= 0)
                    {
                        MessageBox.Show("注文数量が正しくありません。", "エラー", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    var stockRows = context.TStocks
                        .Where(s => s.PrId == detail.ProductId && s.StFlag == VisibleFlag)
                        .OrderBy(s => s.StId)
                        .ToList();

                    int totalStock = stockRows.Sum(s => s.StQuantity);
                    if (totalStock < detail.Quantity)
                    {
                        string productName = context.MProducts
                            .Where(p => p.PrId == detail.ProductId)
                            .Select(p => p.PrName)
                            .FirstOrDefault() ?? $"商品ID {detail.ProductId}";

                        MessageBox.Show(
                            $"商品「{productName}」の在庫が不足しています。\n\n" +
                            $"現在の在庫数：{totalStock:N0} 個\n" +
                            $"注文数量：{detail.Quantity:N0} 個",
                            "在庫不足",
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning);
                        return;
                    }
                }

                // ①-1 在庫減算
                foreach (var detail in groupedDetails)
                {
                    var stockRows = context.TStocks
                        .Where(s => s.PrId == detail.ProductId && s.StFlag == VisibleFlag)
                        .OrderBy(s => s.StId)
                        .ToList();

                    int remaining = detail.Quantity;
                    foreach (var stock in stockRows)
                    {
                        if (remaining <= 0) break;
                        int decrease = Math.Min(stock.StQuantity, remaining);
                        stock.StQuantity -= decrease;
                        remaining -= decrease;
                    }

                    if (remaining > 0)
                    {
                        throw new InvalidOperationException($"商品ID {detail.ProductId} の在庫減算に失敗しました。");
                    }
                }

                // ①-2, ①-3 出庫テーブル・出庫詳細テーブル作成 (SyDate=NULL, SyStateFlag=0, EmId=NULL)
                var syukko = new TSyukko
                {
                    ClId = chumon.ClId,
                    SoId = chumon.SoId,
                    OrId = chumon.OrId,
                    SyDate = null,
                    SyStateFlag = UnconfirmedFlag,
                    EmId = null,
                    SyFlag = VisibleFlag,
                    SyHidden = null
                };

                foreach (var detail in groupedDetails)
                {
                    syukko.TSyukkoDetails.Add(new TSyukkoDetail
                    {
                        PrId = detail.ProductId,
                        SyQuantity = detail.Quantity
                    });
                }

                context.TSyukkos.Add(syukko);

                // ①-4 注文テーブルのデータ変更 (ChStateFlag: 0 -> 1, EmId: 注文確定を行った社員ID)
                chumon.ChStateFlag = ConfirmedFlag;
                if (_loggedInEmployee != null)
                {
                    chumon.EmId = _loggedInEmployee.EmId;
                }

                context.SaveChanges();
                transaction.Commit();

                MessageBox.Show(
                    $"注文ID「{chumon.ChId}」を確定しました。\n\n" +
                    "・在庫数を減算しました。\n" +
                    $"・出庫管理（出庫ID: {syukko.SyId}）にレコードを作成しました。\n" +
                    "・注文状態を確定済みに変更しました。",
                    "注文確定完了",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                ExecuteSearch();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"注文確定処理に失敗しました。\n{ex.InnerException?.Message ?? ex.Message}", "確定エラー", MessageBoxButton.OK, MessageBoxImage.Error);
                ExecuteSearch();
            }
        }
    }

    public class OrderManagementRowModel
    {
        public int ChId { get; set; }
        public int OrId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string SalesOfficeName { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public int Quantity { get; set; }
        public DateTime? OrderDate { get; set; }
        public string OrderDateFormatted => OrderDate.HasValue ? OrderDate.Value.ToString("yyyy/MM/dd") : "-";
        public string OrderStatus { get; set; } = string.Empty;
        public int ManagementFlag { get; set; }
        public int OrderStatusFlag { get; set; }
        public string ChHidden { get; set; } = string.Empty;

        public string FlagFormatted =>
            ManagementFlag switch
            {
                0 => "表示中",
                2 => "非表示",
                _ => $"その他({ManagementFlag})"
            };
    }
}
