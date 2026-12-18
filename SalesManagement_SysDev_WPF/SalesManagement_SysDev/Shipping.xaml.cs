using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.EntityFrameworkCore;

namespace SalesManagement_SysDev
{
    /// <summary>
    /// 12.0 出庫管理画面
    /// 出庫一覧表示・検索・非表示・出庫確定（T_Arrival 作成）を行う。
    /// </summary>
    public partial class Shipping : UserControl
    {
        private const int ActiveFlag = 0;
        private const int HiddenFlag = 2;

        private readonly MEmployee? _loggedInEmployee;
        private bool _isSelectingRow = false;

        public Shipping() : this(null)
        {
        }

        public Shipping(MEmployee? employee)
        {
            _loggedInEmployee = employee;
            InitializeComponent();
            chk_IncludeHidden.Checked += chk_IncludeHidden_Checked;
            chk_IncludeHidden.Unchecked += chk_IncludeHidden_Unchecked;
            LoadShippings();
        }

        private void btn_BackToMainMenu_Click(object sender, RoutedEventArgs e)
        {
            F_Home.ReturnToMainMenu(this);
        }

        private void LoadShippings()
        {
            try
            {
                using var context = new SalesManagementContext();

                var query = context.TSyukkos
                    .AsNoTracking()
                    .Include(s => s.Or).ThenInclude(o => o.Cl)
                    .Include(s => s.Cl)
                    .Include(s => s.Em)
                    .Include(s => s.TSyukkoDetails).ThenInclude(d => d.Pr)
                    .AsQueryable();

                if (chk_IncludeHidden.IsChecked != true)
                    query = query.Where(s => s.SyFlag == ActiveFlag);

                var rows = query
                    .OrderByDescending(s => s.SyDate)
                    .ThenByDescending(s => s.SyId)
                    .ToList()
                    .SelectMany(s => s.TSyukkoDetails.Select(d => new ShippingRow
                    {
                        SyId = s.SyId,
                        OrId = s.OrId,
                        ClId = s.ClId,
                        SoId = s.SoId,
                        EmId = s.EmId,
                        SyDate = s.SyDate,
                        SyFlag = s.SyFlag,
                        SyHidden = s.SyHidden ?? string.Empty,
                        SyStateFlag = s.SyStateFlag,
                        SyDetailId = d.SyDetailId,
                        PrId = d.PrId,
                        ProductName = d.Pr?.PrName ?? "（商品名なし）",
                        SyQuantity = d.SyQuantity,
                        EmployeeName = s.Em?.EmName ?? "未確定",
                        ClientName = s.Cl?.ClName ?? s.Or?.Cl?.ClName ?? "未設定",
                        FlagDisplay = s.SyFlag == HiddenFlag
                            ? "非表示 (2)"
                            : $"通常 ({s.SyFlag})"
                    }))
                    .ToList();

                dg_Syukkos.ItemsSource = rows;
                txt_RecordCount.Text = $"表示件数: {rows.Count} 件";
                UpdateActionButtonsState();
            }
            catch (Exception ex)
            {
                ShowError("出庫一覧の取得に失敗しました。\n" + ex.Message);
            }
        }

        private void UpdateActionButtonsState()
        {
            var selected = dg_Syukkos.SelectedItem as ShippingRow;
            bool hasSelection = selected != null;
            btn_DetailSelected.IsEnabled = hasSelection;
            btn_ConfirmShipping.IsEnabled = hasSelection && selected!.SyFlag == ActiveFlag && (selected.SyStateFlag ?? 0) == 0;
            btn_HideSelected.IsEnabled = hasSelection && selected!.SyFlag == ActiveFlag;
        }

        private void dg_Syukkos_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateActionButtonsState();

            if (dg_Syukkos.SelectedItem is ShippingRow selected)
            {
                _isSelectingRow = true;
                try
                {
                    txt_SearchSyId.Text = selected.SyId.ToString();
                    txt_SearchOrId.Text = selected.OrId.ToString();
                    txt_SearchProductName.Text = selected.ProductName;
                    chk_IncludeHidden.IsChecked = selected.SyFlag == HiddenFlag;
                }
                finally
                {
                    _isSelectingRow = false;
                }
            }
        }

        private void dg_Syukkos_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (dg_Syukkos.SelectedItem is ShippingRow selected)
            {
                OpenDetailModal(selected.SyId);
            }
        }

        private void btn_DetailSelected_Click(object sender, RoutedEventArgs e)
        {
            if (dg_Syukkos.SelectedItem is ShippingRow selected)
            {
                OpenDetailModal(selected.SyId);
            }
        }

        private void OpenDetailModal(int syId)
        {
            try
            {
                using var context = new SalesManagementContext();
                var syukko = context.TSyukkos
                    .AsNoTracking()
                    .Include(s => s.Em)
                    .Include(s => s.Cl)
                    .FirstOrDefault(s => s.SyId == syId);

                if (syukko == null)
                {
                    ShowWarning("対象の出庫データが見つかりません。");
                    return;
                }

                string stateText = syukko.SyStateFlag == 1 ? "出庫確定済" : "未確定";
                detail_txt_Subheader.Text = $"出庫ID: {syukko.SyId} / {stateText}";
                detail_txt_SyId.Text = syukko.SyId.ToString();
                detail_txt_OrId.Text = syukko.OrId.ToString();
                detail_txt_Client.Text = syukko.Cl?.ClName ?? $"顧客ID: {syukko.ClId}";
                detail_txt_Employee.Text = syukko.Em?.EmName ?? "未確定";
                detail_txt_Date.Text = syukko.SyDate.HasValue ? $"{syukko.SyDate:yyyy/MM/dd}" : "未確定";
                detail_txt_Status.Text = stateText;

                var details = context.TSyukkoDetails
                    .AsNoTracking()
                    .Include(d => d.Pr)
                    .Where(d => d.SyId == syId)
                    .Select(d => new SyukkoDetailDisplayModel
                    {
                        SyDetailId = d.SyDetailId,
                        SyId = d.SyId,
                        PrId = d.PrId,
                        PrName = d.Pr != null ? d.Pr.PrName : $"商品ID: {d.PrId}",
                        SyQuantity = d.SyQuantity
                    })
                    .ToList();

                dg_SyukkoDetailItems.ItemsSource = details;
                modal_Detail.Visibility = Visibility.Visible;
            }
            catch (Exception ex)
            {
                ShowError("出庫詳細の取得に失敗しました。\n" + ex.Message);
            }
        }

        private void btn_CloseDetail_Click(object sender, RoutedEventArgs e)
        {
            modal_Detail.Visibility = Visibility.Collapsed;
        }

        private void modal_Detail_Backdrop_Click(object sender, MouseButtonEventArgs e)
        {
            modal_Detail.Visibility = Visibility.Collapsed;
        }

        private void chk_IncludeHidden_Checked(object sender, RoutedEventArgs e)
        {
            if (_isSelectingRow) return;
            LoadShippings();
        }

        private void chk_IncludeHidden_Unchecked(object sender, RoutedEventArgs e)
        {
            if (_isSelectingRow) return;
            LoadShippings();
        }

        private void chk_IncludeHidden_Checked_1(object sender, RoutedEventArgs e)
        {
        }

        private void txt_SearchSyId_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isSelectingRow) return;
            if (txt_SearchOrId.Text != txt_SearchSyId.Text)
            {
                txt_SearchOrId.Text = txt_SearchSyId.Text;
                txt_SearchOrId.CaretIndex = txt_SearchOrId.Text.Length;
            }
        }

        private void btn_Search_Click(object sender, RoutedEventArgs e)
        {
            if (!TryParseOptionalInt(txt_SearchSyId.Text, out int? syId) ||
                !TryParseOptionalInt(txt_SearchOrId.Text, out int? orId))
            {
                ShowWarning("出庫ID・受注IDは1以上の整数で入力してください。");
                return;
            }

            try
            {
                using var context = new SalesManagementContext();

                var query = context.TSyukkos
                    .AsNoTracking()
                    .Include(s => s.Or).ThenInclude(o => o.Cl)
                    .Include(s => s.Cl)
                    .Include(s => s.Em)
                    .Include(s => s.TSyukkoDetails).ThenInclude(d => d.Pr)
                    .AsQueryable();

                if (syId.HasValue)
                    query = query.Where(s => s.SyId == syId.Value);
                if (orId.HasValue)
                    query = query.Where(s => s.OrId == orId.Value);
                if (chk_IncludeHidden.IsChecked != true)
                    query = query.Where(s => s.SyFlag == ActiveFlag);

                string productName = txt_SearchProductName.Text?.Trim() ?? string.Empty;

                var rows = query
                    .OrderByDescending(s => s.SyDate)
                    .ThenByDescending(s => s.SyId)
                    .ToList()
                    .SelectMany(s => s.TSyukkoDetails
                        .Where(d => string.IsNullOrWhiteSpace(productName) ||
                            (d.Pr?.PrName?.Contains(
                                productName, StringComparison.OrdinalIgnoreCase) ?? false))
                        .Select(d => new ShippingRow
                        {
                            SyId = s.SyId,
                            OrId = s.OrId,
                            ClId = s.ClId,
                            SoId = s.SoId,
                            EmId = s.EmId,
                            SyDate = s.SyDate,
                            SyFlag = s.SyFlag,
                            SyHidden = s.SyHidden ?? string.Empty,
                            SyStateFlag = s.SyStateFlag,
                            SyDetailId = d.SyDetailId,
                            PrId = d.PrId,
                            ProductName = d.Pr?.PrName ?? "（商品名なし）",
                            SyQuantity = d.SyQuantity,
                            EmployeeName = s.Em?.EmName ?? "未確定",
                            ClientName = s.Cl?.ClName ?? s.Or?.Cl?.ClName ?? "未設定",
                            FlagDisplay = s.SyFlag == HiddenFlag
                                ? "非表示 (2)"
                                : $"通常 ({s.SyFlag})"
                        }))
                    .ToList();

                dg_Syukkos.ItemsSource = rows;
                txt_RecordCount.Text = $"表示件数: {rows.Count} 件";
            }
            catch (Exception ex)
            {
                ShowError("出庫検索に失敗しました。\n" + ex.Message);
            }
        }

        private void btn_Clear_Click(object sender, RoutedEventArgs e)
        {
            txt_SearchSyId.Clear();
            txt_SearchOrId.Clear();
            txt_SearchProductName.Clear();
            chk_IncludeHidden.IsChecked = false;
            LoadShippings();
        }

        // =====================================================================
        // 12.4 出庫確定機能 (SyStateFlag 0 -> 1, T_Arrival / T_ArrivalDetail 作成)
        // =====================================================================
        private void btn_ConfirmShipping_Click(object sender, RoutedEventArgs e)
        {
            if (dg_Syukkos.SelectedItem is not ShippingRow selected)
            {
                ShowWarning("出庫確定する項目を一覧から選択してください。");
                return;
            }

            if (selected.SyFlag != ActiveFlag)
            {
                ShowWarning("非表示の出庫情報は確定できません。");
                return;
            }

            if (selected.SyStateFlag == 1)
            {
                ShowInfo("選択された出庫情報は既に出庫確定済みです。");
                return;
            }

            var result = MessageBox.Show(
                $"出庫ID: {selected.SyId}（受注ID: {selected.OrId}）を出庫確定しますか？\n\n" +
                "・出庫状態フラグを 1 (出庫確定) に更新します。\n" +
                "・入荷テーブル (入荷管理) にレコードを作成します。",
                "出庫確定確認",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result != MessageBoxResult.Yes) return;

            try
            {
                using var context = new SalesManagementContext();
                using var transaction = context.Database.BeginTransaction();

                var syukko = context.TSyukkos
                    .Include(s => s.TSyukkoDetails)
                    .FirstOrDefault(s => s.SyId == selected.SyId);

                if (syukko == null)
                {
                    ShowWarning("対象の出庫情報が見つかりません。");
                    return;
                }

                if (syukko.SyFlag != ActiveFlag)
                {
                    ShowWarning("非表示の出庫情報は確定できません。");
                    return;
                }

                if ((syukko.SyStateFlag ?? 0) == 1)
                {
                    ShowInfo("選択された出庫情報は既に出庫確定済みです。");
                    return;
                }

                if (syukko.TSyukkoDetails.Count == 0)
                {
                    ShowWarning("出庫明細が存在しないため確定できません。");
                    return;
                }

                if (context.TArrivals.Any(a => a.OrId == syukko.OrId && a.ArFlag != HiddenFlag))
                {
                    ShowWarning("この受注の入荷データは既に作成されています。");
                    return;
                }

                // 設計書 p.19 ①-1, ①-2: T_Arrival / T_ArrivalDetail 作成 (ArDate=NULL, ArStateFlag=0, EmId=NULL)
                var arrival = new TArrival
                {
                    SoId = syukko.SoId,
                    ClId = syukko.ClId,
                    OrId = syukko.OrId,
                    ArDate = null,
                    ArStateFlag = 0,
                    EmId = null,
                    ArFlag = ActiveFlag,
                    ArHidden = null
                };

                foreach (var detail in syukko.TSyukkoDetails)
                {
                    arrival.TArrivalDetails.Add(new TArrivalDetail
                    {
                        PrId = detail.PrId,
                        ArQuantity = detail.SyQuantity
                    });
                }

                context.TArrivals.Add(arrival);

                // 設計書 p.19 ①-3: T_Syukko 更新 (SyDate=今日, SyStateFlag=1, EmId=確定社員ID)
                syukko.SyDate = DateTime.Today;
                syukko.SyStateFlag = 1;
                if (_loggedInEmployee != null)
                {
                    syukko.EmId = _loggedInEmployee.EmId;
                }

                context.SaveChanges();
                transaction.Commit();

                ShowInfo($"出庫ID: {selected.SyId} を出庫確定し、入荷管理（入荷ID: {arrival.ArId}）へ送信しました。");
                LoadShippings();
            }
            catch (Exception ex)
            {
                ShowError("出庫確定に失敗しました。\n" + ex.Message);
            }
        }

        private void btn_HideSelected_Click(object sender, RoutedEventArgs e)
        {
            if (dg_Syukkos.SelectedItem is not ShippingRow selected)
            {
                ShowWarning("非表示にする出庫情報を一覧から選択してください。");
                return;
            }

            hide_txt_TargetInfo.Text =
                $"出庫ID: {selected.SyId} / 受注ID: {selected.OrId} / 商品: {selected.ProductName}";
            hide_txt_Reason.Text = selected.SyHidden;
            modal_Hide.Tag = selected.SyId;
            modal_Hide.Visibility = Visibility.Visible;
        }

        private void btn_ExecuteHide_Click(object sender, RoutedEventArgs e)
        {
            if (modal_Hide.Tag is not int syId)
            {
                ShowWarning("非表示対象を特定できません。");
                return;
            }

            try
            {
                using var context = new SalesManagementContext();
                var shipping = context.TSyukkos.FirstOrDefault(s => s.SyId == syId);

                if (shipping == null)
                {
                    ShowWarning("対象の出庫情報が見つかりません。");
                    return;
                }

                shipping.SyFlag = HiddenFlag;
                shipping.SyHidden = string.IsNullOrWhiteSpace(hide_txt_Reason.Text)
                    ? "管理者による非表示設定"
                    : hide_txt_Reason.Text.Trim();

                context.SaveChanges();
                modal_Hide.Visibility = Visibility.Collapsed;
                ShowInfo("出庫情報を非表示にしました。");
                LoadShippings();
            }
            catch (Exception ex)
            {
                ShowError("出庫情報の非表示に失敗しました。\n" + ex.Message);
            }
        }

        private void btn_CancelHide_Click(object sender, RoutedEventArgs e)
        {
            modal_Hide.Visibility = Visibility.Collapsed;
        }

        private void modal_Hide_Backdrop_Click(object sender, MouseButtonEventArgs e)
        {
            modal_Hide.Visibility = Visibility.Collapsed;
        }

        private static bool TryParseOptionalInt(string? text, out int? value)
        {
            value = null;
            if (string.IsNullOrWhiteSpace(text))
                return true;
            if (!int.TryParse(text.Trim(), out int parsed) || parsed < 1)
                return false;
            value = parsed;
            return true;
        }

        private static void ShowWarning(string message) =>
            MessageBox.Show(message, "出庫管理", MessageBoxButton.OK, MessageBoxImage.Warning);

        private static void ShowError(string message) =>
            MessageBox.Show(message, "出庫管理", MessageBoxButton.OK, MessageBoxImage.Error);

        private static void ShowInfo(string message) =>
            MessageBox.Show(message, "出庫管理", MessageBoxButton.OK, MessageBoxImage.Information);

        private sealed class ShippingRow
        {
            public int SyId { get; set; }
            public int OrId { get; set; }
            public int ClId { get; set; }
            public int SoId { get; set; }
            public int? EmId { get; set; }
            public DateTime? SyDate { get; set; }
            public int SyFlag { get; set; }
            public string SyHidden { get; set; } = string.Empty;
            public int? SyStateFlag { get; set; }
            public string StateDisplay => SyStateFlag == 1 ? "出庫確定" : "準備中";
            public int SyDetailId { get; set; }
            public int PrId { get; set; }
            public string ProductName { get; set; } = string.Empty;
            public int SyQuantity { get; set; }
            public string EmployeeName { get; set; } = string.Empty;
            public string ClientName { get; set; } = string.Empty;
            public string FlagDisplay { get; set; } = string.Empty;
        }
    }

    public class SyukkoDetailDisplayModel
    {
        public int SyDetailId { get; set; }
        public int SyId { get; set; }
        public int PrId { get; set; }
        public string PrName { get; set; } = string.Empty;
        public int SyQuantity { get; set; }
    }
}
