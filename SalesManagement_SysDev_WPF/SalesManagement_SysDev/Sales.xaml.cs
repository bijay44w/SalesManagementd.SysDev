using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace SalesManagement_SysDev
{
    public partial class Sales : UserControl
    {
        private readonly SalesService _salesService = new();
        private List<SaleDisplayModel> _cachedList = new();
        private List<MSalesOffice> _offices = new();
        private int _selectedSaleIdForHide = 0;
        private bool _isSelectingRow = false;

        public Sales()
        {
            InitializeComponent();
            Loaded += Sales_Loaded;
        }

        private void btn_BackToMainMenu_Click(object sender, RoutedEventArgs e)
        {
            F_Home.ReturnToMainMenu(this);
        }

        private void Sales_Loaded(object sender, RoutedEventArgs e)
        {
            LoadMasters();
            ExecuteSearch();
            UpdateActionButtonsState();
        }

        private void LoadMasters()
        {
            _offices = _salesService.GetSalesOffices();

            // 検索コンボ用 (先頭に「すべて」を追加)
            var searchOffices = new List<MSalesOffice>
            {
                new MSalesOffice { SoId = 0, SoName = "すべての営業所" }
            };
            searchOffices.AddRange(_offices);
            cmb_SearchOffice.ItemsSource = searchOffices;
            cmb_SearchOffice.SelectedIndex = 0;
        }

        // =====================================================================
        // 検索機能
        // =====================================================================
        private void ExecuteSearch()
        {
            int? saId = null;
            if (int.TryParse(txt_SearchSaId.Text.Trim(), out int id))
            {
                saId = id;
            }

            string clName = txt_SearchClName.Text.Trim();
            string emName = txt_SearchEmName.Text.Trim();

            int? orId = null;
            if (int.TryParse(txt_SearchOrId.Text.Trim(), out int oId))
            {
                orId = oId;
            }

            int? soId = null;
            if (cmb_SearchOffice.SelectedValue is int sId && sId > 0)
            {
                soId = sId;
            }

            DateTime? dateFrom = dp_SearchDateFrom.SelectedDate;
            DateTime? dateTo = dp_SearchDateTo.SelectedDate;
            bool includeHidden = chk_IncludeHidden.IsChecked == true;

            var results = _salesService.SearchSales(saId, clName, soId, emName, orId, dateFrom, dateTo, includeHidden);
            _cachedList = results;

            dg_Sales.ItemsSource = _cachedList;
            txt_RecordCount.Text = $"表示件数: {_cachedList.Count} 件";
            UpdateActionButtonsState();
        }

        private void btn_Search_Click(object sender, RoutedEventArgs e)
        {
            ExecuteSearch();
        }

        private void btn_Clear_Click(object sender, RoutedEventArgs e)
        {
            txt_SearchSaId.Text = string.Empty;
            txt_SearchClName.Text = string.Empty;
            txt_SearchEmName.Text = string.Empty;
            txt_SearchOrId.Text = string.Empty;
            cmb_SearchOffice.SelectedIndex = 0;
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

        private void chk_IncludeHidden_Click(object sender, RoutedEventArgs e)
        {
            if (_isSelectingRow) return;
            ExecuteSearch();
        }

        private void cmb_Filter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isSelectingRow) return;
            if (IsLoaded)
            {
                ExecuteSearch();
            }
        }

        private void dp_Filter_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isSelectingRow) return;
            if (IsLoaded)
            {
                ExecuteSearch();
            }
        }

        private void UpdateActionButtonsState()
        {
            bool hasSelection = dg_Sales.SelectedItem is SaleDisplayModel;
            btn_DetailSelected.IsEnabled = hasSelection;
            btn_HideSelected.IsEnabled = hasSelection;
        }

        private void dg_Sales_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateActionButtonsState();

            if (dg_Sales.SelectedItem is SaleDisplayModel selected)
            {
                _isSelectingRow = true;
                try
                {
                    txt_SearchSaId.Text = selected.SaId.ToString();
                    txt_SearchClName.Text = selected.ClName;
                    cmb_SearchOffice.SelectedValue = selected.SoId;
                    txt_SearchEmName.Text = selected.EmName;
                    txt_SearchOrId.Text = selected.OrId.ToString();
                    dp_SearchDateFrom.SelectedDate = selected.SaDate;
                    dp_SearchDateTo.SelectedDate = selected.SaDate;
                    chk_IncludeHidden.IsChecked = selected.SaFlag == 2;
                }
                finally
                {
                    _isSelectingRow = false;
                }
            }
        }

        private void dg_Sales_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (dg_Sales.SelectedItem is SaleDisplayModel selected)
            {
                OpenDetailModal(selected.SaId);
            }
        }

        // =====================================================================
        // 詳細確認
        // =====================================================================
        private void btn_DetailSelected_Click(object sender, RoutedEventArgs e)
        {
            if (dg_Sales.SelectedItem is SaleDisplayModel selected)
            {
                OpenDetailModal(selected.SaId);
            }
        }

        private void OpenDetailModal(int saId)
        {
            var sale = _cachedList.FirstOrDefault(s => s.SaId == saId);
            if (sale == null) return;

            detail_txt_Subheader.Text = $"売上ID: {sale.SaId} / 受注ID: {sale.OrId}";
            detail_txt_SaId.Text = sale.SaId.ToString();
            detail_txt_OrIdFlag.Text = $"受注ID: {sale.OrId} ({sale.FlagFormatted})";
            detail_txt_Client.Text = sale.ClName;
            detail_txt_OfficeEmployee.Text = $"{sale.SoName} ｜ {sale.EmName}";
            detail_txt_Date.Text = sale.SaDateFormatted;
            detail_txt_Total.Text = sale.TotalAmountFormatted;

            var details = _salesService.GetSaleDetails(saId);
            dg_DetailItems.ItemsSource = details;

            modal_Detail.Visibility = Visibility.Visible;
        }

        private void btn_CloseDetail_Click(object sender, RoutedEventArgs e)
        {
            modal_Detail.Visibility = Visibility.Collapsed;
        }

        private void modal_Detail_Backdrop_Click(object sender, MouseButtonEventArgs e)
        {
            modal_Detail.Visibility = Visibility.Collapsed;
        }

        // =====================================================================
        // 非表示 (論理削除)
        // =====================================================================
        private void btn_HideSelected_Click(object sender, RoutedEventArgs e)
        {
            if (dg_Sales.SelectedItem is SaleDisplayModel selected)
            {
                _selectedSaleIdForHide = selected.SaId;
                hide_txt_TargetInfo.Text = $"売上ID: {selected.SaId} ／ 顧客: {selected.ClName} (金額: {selected.TotalAmountFormatted})";
                hide_txt_Reason.Text = "伝票取消による非表示設定";

                modal_Hide.Visibility = Visibility.Visible;
                hide_txt_Reason.Focus();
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

        private void btn_ExecuteHide_Click(object sender, RoutedEventArgs e)
        {
            if (_selectedSaleIdForHide <= 0) return;

            string reason = hide_txt_Reason.Text.Trim();
            var (success, message) = _salesService.HideSale(_selectedSaleIdForHide, reason);

            if (success)
            {
                MessageBox.Show(message, "非表示設定完了", MessageBoxButton.OK, MessageBoxImage.Information);
                modal_Hide.Visibility = Visibility.Collapsed;
                ExecuteSearch();
            }
            else
            {
                MessageBox.Show(message, "処理失敗", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }
}
