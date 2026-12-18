using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace SalesManagement_SysDev
{
    /// <summary>
    /// Shipment.xaml の相互作用ロジック (14. 出荷管理)
    /// </summary>
    public partial class Shipment : UserControl
    {
        private readonly ShipmentService _shipmentService = new ShipmentService();
        private readonly MEmployee? _loggedInEmployee;
        private List<ShipmentDisplayModel> _currentList = new List<ShipmentDisplayModel>();
        private bool _isSelectingRow = false;

        public Shipment()
        {
            InitializeComponent();
            Loaded += Shipment_Loaded;
        }

        public Shipment(MEmployee? employee) : this()
        {
            _loggedInEmployee = employee;
        }

        private void btn_BackToMainMenu_Click(object sender, RoutedEventArgs e)
        {
            F_Home.ReturnToMainMenu(this);
        }

        private void Shipment_Loaded(object sender, RoutedEventArgs e)
        {
            LoadMasterData();
            ExecuteSearch();
        }

        // =====================================================================
        // マスタデータ読み込み
        // =====================================================================
        private void LoadMasterData()
        {
            try
            {
                var offices = _shipmentService.GetSalesOffices();
                var searchOffices = new List<MSalesOffice>
                {
                    new MSalesOffice { SoId = 0, SoName = "すべての営業所" }
                };
                searchOffices.AddRange(offices);
                cmb_SearchOffice.ItemsSource = searchOffices;
                cmb_SearchOffice.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"マスタデータの読み込みに失敗しました: {ex.Message}", "エラー", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // =====================================================================
        // 検索実行
        // =====================================================================
        private void ExecuteSearch()
        {
            int? shId = null;
            if (int.TryParse(txt_SearchShId.Text.Trim(), out int parsedShId) && parsedShId > 0)
            {
                shId = parsedShId;
            }

            int? orId = null;
            if (int.TryParse(txt_SearchOrId.Text.Trim(), out int parsedOrId) && parsedOrId > 0)
            {
                orId = parsedOrId;
            }

            string? clName = string.IsNullOrWhiteSpace(txt_SearchClName.Text) ? null : txt_SearchClName.Text.Trim();

            int? soId = null;
            if (cmb_SearchOffice.SelectedValue is int selectedSoId && selectedSoId > 0)
            {
                soId = selectedSoId;
            }

            string? emName = string.IsNullOrWhiteSpace(txt_SearchEmName.Text) ? null : txt_SearchEmName.Text.Trim();

            int? stateFlag = null;
            if (cmb_SearchState.SelectedItem is ComboBoxItem item && item.Tag != null)
            {
                if (int.TryParse(item.Tag.ToString(), out int sFlag))
                {
                    stateFlag = sFlag;
                }
            }

            DateTime? dateFrom = dp_SearchDateFrom.SelectedDate;
            DateTime? dateTo = dp_SearchDateTo.SelectedDate;
            bool includeHidden = chk_IncludeHidden.IsChecked == true;

            _currentList = _shipmentService.SearchShipments(
                shId: shId,
                orId: orId,
                clName: clName,
                soId: soId,
                emName: emName,
                dateFrom: dateFrom,
                dateTo: dateTo,
                stateFlag: stateFlag,
                includeHidden: includeHidden);

            dg_Shipments.ItemsSource = _currentList;
            txt_RecordCount.Text = $"表示件数: {_currentList.Count} 件";
            UpdateToolbarButtons();
        }

        private void UpdateToolbarButtons()
        {
            var selected = dg_Shipments.SelectedItem as ShipmentDisplayModel;
            bool hasSelection = selected != null;
            btn_OpenDetail.IsEnabled = hasSelection;
            btn_ConfirmShipmentToolbar.IsEnabled = hasSelection && selected!.ShStateFlag != 1;
            btn_OpenHide.IsEnabled = hasSelection;
        }

        private void btn_Search_Click(object sender, RoutedEventArgs e) => ExecuteSearch();

        private void btn_Clear_Click(object sender, RoutedEventArgs e)
        {
            txt_SearchShId.Text = string.Empty;
            txt_SearchOrId.Text = string.Empty;
            txt_SearchClName.Text = string.Empty;
            if (cmb_SearchOffice.Items.Count > 0) cmb_SearchOffice.SelectedIndex = 0;
            txt_SearchEmName.Text = string.Empty;
            if (cmb_SearchState.Items.Count > 0) cmb_SearchState.SelectedIndex = 0;
            dp_SearchDateFrom.SelectedDate = null;
            dp_SearchDateTo.SelectedDate = null;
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
            if (_isSelectingRow) return;
            if (IsLoaded) ExecuteSearch();
        }

        private void dp_Filter_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isSelectingRow) return;
            if (IsLoaded) ExecuteSearch();
        }

        private void chk_IncludeHidden_Click(object sender, RoutedEventArgs e)
        {
            if (_isSelectingRow) return;
            ExecuteSearch();
        }

        private void dg_Shipments_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateToolbarButtons();

            if (dg_Shipments.SelectedItem is ShipmentDisplayModel selected)
            {
                _isSelectingRow = true;
                try
                {
                    txt_SearchShId.Text = selected.ShId.ToString();
                    txt_SearchOrId.Text = selected.OrId.ToString();
                    txt_SearchClName.Text = selected.ClName;
                    cmb_SearchOffice.SelectedValue = selected.SoId;
                    txt_SearchEmName.Text = selected.EmName;

                    if (selected.ShStateFlag == 1)
                        cmb_SearchState.SelectedIndex = 2; // 確定済
                    else if (selected.ShStateFlag == 0)
                        cmb_SearchState.SelectedIndex = 1; // 未確定
                    else
                        cmb_SearchState.SelectedIndex = 0; // すべて

                    dp_SearchDateFrom.SelectedDate = selected.ShFinishDate;
                    dp_SearchDateTo.SelectedDate = selected.ShFinishDate;
                    chk_IncludeHidden.IsChecked = selected.ShFlag == 2;
                }
                finally
                {
                    _isSelectingRow = false;
                }
            }
        }

        private void dg_Shipments_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (dg_Shipments.SelectedItem is ShipmentDisplayModel)
            {
                OpenDetailModal();
            }
        }

        // =====================================================================
        // モーダル 2: 出荷詳細・確定
        // =====================================================================
        private void btn_OpenDetail_Click(object sender, RoutedEventArgs e) => OpenDetailModal();

        private void OpenDetailModal()
        {
            if (dg_Shipments.SelectedItem is not ShipmentDisplayModel selected) return;

            detail_txt_HeaderTitle.Text = "出荷詳細情報";
            detail_txt_Subheader.Text = $"出荷ID: {selected.ShId} / 受注ID: {selected.OrId}";
            detail_txt_ShId.Text = $"出荷ID: {selected.ShId} (受注ID: {selected.OrId})";
            detail_txt_State.Text = $"{selected.StateFormatted} ({selected.FlagFormatted})";
            detail_txt_Client.Text = selected.ClName;
            detail_txt_Office.Text = $"{selected.SoName} ｜ {selected.EmName}";
            detail_txt_Date.Text = selected.ShFinishDateFormatted;
            detail_txt_TotalQty.Text = $"{selected.TotalQuantity:N0} 個（{selected.DetailCount} 品目）";

            modal_Detail.Tag = selected.ShId;

            // 確定ボタンの活性・非活性制御
            btn_ConfirmShipment.IsEnabled = (selected.ShStateFlag != 1);
            btn_ConfirmShipment.Content = (selected.ShStateFlag == 1) ? "✔ 確定済み（売上作成完了）" : "✔ 出荷を確定する（売上作成）";

            var details = _shipmentService.GetShipmentDetails(selected.ShId);
            detail_dg_Items.ItemsSource = details;

            modal_Detail.Visibility = Visibility.Visible;
        }

        private void btn_CloseDetail_Click(object sender, RoutedEventArgs e) => modal_Detail.Visibility = Visibility.Collapsed;

        private void modal_Detail_Backdrop_Click(object sender, MouseButtonEventArgs e) => modal_Detail.Visibility = Visibility.Collapsed;

        private void btn_ConfirmToolbar_Click(object sender, RoutedEventArgs e)
        {
            if (dg_Shipments.SelectedItem is ShipmentDisplayModel selected)
            {
                ExecuteConfirmShipment(selected.ShId);
            }
        }

        private void btn_ConfirmShipment_Click(object sender, RoutedEventArgs e)
        {
            if (modal_Detail.Tag is not int shId || shId <= 0) return;
            ExecuteConfirmShipment(shId);
        }

        private void ExecuteConfirmShipment(int shId)
        {
            var confirm = MessageBox.Show(
                $"出荷ID: {shId} を確定しますか？\n出荷を確定すると、売上情報が作成されます。",
                "出荷確定確認",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;

            var (success, msg) = _shipmentService.ConfirmShipment(shId, _loggedInEmployee?.EmId);

            if (success)
            {
                MessageBox.Show(msg, "確定完了", MessageBoxButton.OK, MessageBoxImage.Information);
                modal_Detail.Visibility = Visibility.Collapsed;
                ExecuteSearch();
            }
            else
            {
                MessageBox.Show(msg, "確定エラー", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // =====================================================================
        // モーダル 3: 出荷非表示設定 (論理削除)
        // =====================================================================
        private void btn_OpenHide_Click(object sender, RoutedEventArgs e)
        {
            if (dg_Shipments.SelectedItem is not ShipmentDisplayModel selected) return;

            hide_txt_TargetInfo.Text = $"出荷ID: {selected.ShId} / 受注ID: {selected.OrId} / 顧客: {selected.ClName}";
            hide_txt_Reason.Text = string.IsNullOrWhiteSpace(selected.ShHidden) ? "出荷取消による非表示設定" : selected.ShHidden;
            modal_Hide.Tag = selected.ShId;

            modal_Hide.Visibility = Visibility.Visible;
        }

        private void btn_CancelHide_Click(object sender, RoutedEventArgs e) => modal_Hide.Visibility = Visibility.Collapsed;

        private void modal_Hide_Backdrop_Click(object sender, MouseButtonEventArgs e) => modal_Hide.Visibility = Visibility.Collapsed;

        private void btn_ExecuteHide_Click(object sender, RoutedEventArgs e)
        {
            if (modal_Hide.Tag is not int shId || shId <= 0) return;

            string reason = hide_txt_Reason.Text.Trim();
            var (success, msg) = _shipmentService.HideShipment(shId, reason);

            if (success)
            {
                MessageBox.Show(msg, "非表示完了", MessageBoxButton.OK, MessageBoxImage.Information);
                modal_Hide.Visibility = Visibility.Collapsed;
                ExecuteSearch();
            }
            else
            {
                MessageBox.Show(msg, "非表示エラー", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
