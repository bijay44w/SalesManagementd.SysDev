
using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace SalesManagement_SysDev
{
    /// <summary>
    /// 在庫管理画面
    /// 在庫登録・更新・一覧・検索・非表示を管理する。
    /// </summary>
    public partial class Inventory : UserControl
    {
        private readonly StockService _stockService = new();
        private readonly ProductService _productService = new();

        private System.Collections.Generic.List<StockDisplayModel>
            _cachedStockList = new();

        private int _selectedStockId = 0;
        private StockDisplayModel? _detailStock;

        public Inventory()
        {
            InitializeComponent();
            Loaded += Inventory_Loaded;
        }

        private void btn_BackToMainMenu_Click(object sender, RoutedEventArgs e)
        {
            F_Home.ReturnToMainMenu(this);
        }

        // =========================================================
        // 初期表示
        // =========================================================

        private void Inventory_Loaded(object sender, RoutedEventArgs e)
        {
            LoadMainMasters();
            ExecuteMainSearch();
            UpdateMainActionButtonsState();
        }

        private void LoadMainMasters()
        {
            try
            {
                cmb_MainMaker.ItemsSource = _productService.GetMakers();
                cmb_MainMaker.SelectedIndex = -1;
            }
            catch (Exception ex)
            {
                ShowError("マスタ情報の取得に失敗しました。", ex);
            }
        }

        // =========================================================
        // メイン一覧・検索
        // =========================================================

        private void ExecuteMainSearch()
        {
            try
            {
                int? stockId = null;

                if (!string.IsNullOrWhiteSpace(txt_MainStId.Text))
                {
                    if (!int.TryParse(txt_MainStId.Text, out int id)
                        || id <= 0)
                    {
                        ShowMessage("在庫IDは正しい数値で入力してください。");
                        return;
                    }

                    stockId = id;
                }

                int? makerId = null;

                if (cmb_MainMaker.SelectedValue != null)
                {
                    makerId = Convert.ToInt32(
                        cmb_MainMaker.SelectedValue);
                }

                bool includeHidden =
                    chk_MainIncludeHidden.IsChecked == true;

                _cachedStockList = _stockService.SearchStocks(
                    stId: stockId,
                    prName: txt_MainPrName.Text,
                    maId: makerId,
                    includeHidden: includeHidden
                );

                if (chk_MainBelowSafety.IsChecked == true)
                {
                    _cachedStockList = _cachedStockList
                        .Where(s => s.StQuantity < s.PrSafetyStock)
                        .ToList();
                }

                dg_MainStocks.ItemsSource = null;
                dg_MainStocks.ItemsSource = _cachedStockList;

                txt_MainStockCount.Text =
                    $"該当件数：{_cachedStockList.Count}件";

                UpdateMainActionButtonsState();
            }
            catch (Exception ex)
            {
                ShowError("在庫検索に失敗しました。", ex);
            }
        }

        private void SearchField_KeyDown(
            object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                ExecuteMainSearch();
            }
        }

        private void chk_Filter_Click(
            object sender, RoutedEventArgs e)
        {
            ExecuteMainSearch();
        }

        private void btn_MainSearch_Click(
            object sender, RoutedEventArgs e)
        {
            ExecuteMainSearch();
        }

        private void btn_MainClear_Click(
            object sender, RoutedEventArgs e)
        {
            txt_MainStId.Clear();
            txt_MainPrName.Clear();

            cmb_MainMaker.SelectedIndex = -1;
            chk_MainBelowSafety.IsChecked = false;
            chk_MainIncludeHidden.IsChecked = false;

            ExecuteMainSearch();
        }

        private void dg_MainStocks_SelectionChanged(
            object sender, SelectionChangedEventArgs e)
        {
            UpdateMainActionButtonsState();
        }

        private void dg_MainStocks_MouseDoubleClick(
            object sender, MouseButtonEventArgs e)
        {
            if (dg_MainStocks.SelectedItem is StockDisplayModel stock)
            {
                OpenDetailModal(stock);
            }
        }

        private void btn_MainDetailSelected_Click(
            object sender, RoutedEventArgs e)
        {
            if (dg_MainStocks.SelectedItem is StockDisplayModel stock)
            {
                OpenDetailModal(stock);
            }
            else
            {
                ShowMessage("詳細を表示する在庫を選択してください。");
            }
        }

        private void OpenDetailModal(StockDisplayModel stock)
        {
            _detailStock = stock;
            detail_txt_Subheader.Text = $"在庫ID: {stock.StId} / 商品ID: {stock.PrId}";
            detail_txt_StId.Text = $"在庫ID: {stock.StId} (商品ID: {stock.PrId})";
            detail_txt_StockStatus.Text = stock.StockStatus;
            detail_txt_PrName.Text = string.IsNullOrWhiteSpace(stock.PrName) ? "-" : stock.PrName;
            detail_txt_Maker.Text = string.IsNullOrWhiteSpace(stock.MaName) ? "-" : stock.MaName;
            detail_txt_SmallClass.Text = string.IsNullOrWhiteSpace(stock.ScName) ? "-" : stock.ScName;
            detail_txt_ModelNumber.Text = string.IsNullOrWhiteSpace(stock.PrModelNumber) ? "-" : stock.PrModelNumber;
            detail_txt_Color.Text = string.IsNullOrWhiteSpace(stock.PrColor) ? "-" : stock.PrColor;
            detail_txt_Price.Text = stock.PriceFormatted;
            detail_txt_Flag.Text = stock.FlagFormatted;
            detail_txt_Quantity.Text = stock.QuantityFormatted;
            detail_txt_SafetyStock.Text = $"{stock.PrSafetyStock:N0} 個";

            modal_Detail.Visibility = Visibility.Visible;
        }

        private void btn_DetailToEdit_Click(
            object sender, RoutedEventArgs e)
        {
            modal_Detail.Visibility = Visibility.Collapsed;
            if (_detailStock != null)
            {
                OpenInventoryUpdate(_detailStock);
            }
        }

        private void btn_CloseDetail_Click(
            object sender, RoutedEventArgs e)
        {
            modal_Detail.Visibility = Visibility.Collapsed;
        }

        private void modal_Detail_Backdrop_Click(
            object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource == sender)
            {
                modal_Detail.Visibility = Visibility.Collapsed;
            }
        }

        private void UpdateMainActionButtonsState()
        {
            bool selected =
                dg_MainStocks.SelectedItem is StockDisplayModel;

            btn_MainDetailSelected.IsEnabled = selected;
            btn_MainEditSelected.IsEnabled = selected;
            btn_MainHideSelected.IsEnabled = selected;
        }

        // =========================================================
        // メイン操作ボタン
        // =========================================================

        private void btn_MainEditSelected_Click(
            object sender, RoutedEventArgs e)
        {
            if (dg_MainStocks.SelectedItem is StockDisplayModel stock)
            {
                OpenInventoryUpdate(stock);
            }
            else
            {
                ShowMessage("更新する在庫を選択してください。");
            }
        }

        private void btn_MainHideSelected_Click(
            object sender, RoutedEventArgs e)
        {
            if (dg_MainStocks.SelectedItem is StockDisplayModel stock)
            {
                OpenInventoryHide(stock);
            }
            else
            {
                ShowMessage("非表示にする在庫を選択してください。");
            }
        }

        // =========================================================
        // 在庫更新
        // =========================================================

        private void OpenInventoryUpdate(StockDisplayModel stock)
        {
            _selectedStockId = stock.StId;

            ClearUpdateMessage();

            upd_txt_SearchStId.Text = stock.StId.ToString();

            LoadStockForUpdate(stock.StId);

            modal_InventoryUpdate.Visibility =
                Visibility.Visible;
        }

        private void modal_InventoryUpdate_Backdrop_MouseLeftButtonDown(
            object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource == sender)
            {
                CloseInventoryUpdate();
            }
        }

        private void btn_CloseInventoryUpdate_Click(
            object sender, RoutedEventArgs e)
        {
            CloseInventoryUpdate();
        }

        private void CloseInventoryUpdate()
        {
            modal_InventoryUpdate.Visibility =
                Visibility.Collapsed;

            _selectedStockId = 0;
        }

        private void upd_txt_SearchStId_KeyUp(
            object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                LoadStockForUpdateFromText();
            }
        }

        private void btn_LoadStockForUpdate_Click(
            object sender, RoutedEventArgs e)
        {
            LoadStockForUpdateFromText();
        }

        private void LoadStockForUpdateFromText()
        {
            if (!int.TryParse(
                upd_txt_SearchStId.Text, out int stockId)
                || stockId <= 0)
            {
                ShowUpdateError("正しい在庫IDを入力してください。");
                return;
            }

            LoadStockForUpdate(stockId);
        }

        private void LoadStockForUpdate(int stockId)
        {
            var stock = _stockService.GetStockById(stockId);

            if (stock == null)
            {
                ShowUpdateError("対象の在庫が見つかりません。");
                return;
            }

            var display = _stockService.ToDisplayModel(stock);

            _selectedStockId = stock.StId;

            upd_txt_DisplayPrName.Text = display.PrName;
            upd_txt_DisplayMaker.Text = display.MaName;
            upd_txt_DisplaySafetyStock.Text =
                display.PrSafetyStock.ToString();

            upd_txt_DisplayCurrentQty.Text =
                display.StQuantity.ToString();

            upd_txt_Quantity.Text =
                display.StQuantity.ToString();

            foreach (ComboBoxItem item in upd_cmb_StFlag.Items)
            {
                if (Convert.ToInt32(item.Tag) == stock.StFlag)
                {
                    upd_cmb_StFlag.SelectedItem = item;
                    break;
                }
            }
        }

        private void btn_ExecuteInventoryUpdate_Click(
            object sender, RoutedEventArgs e)
        {
            if (_selectedStockId <= 0)
            {
                ShowUpdateError("更新対象の在庫を読み込んでください。");
                return;
            }

            if (!int.TryParse(
                upd_txt_Quantity.Text, out int quantity)
                || quantity < 0)
            {
                ShowUpdateError(
                    "在庫数は0以上の整数で入力してください。");
                return;
            }

            if (upd_cmb_StFlag.SelectedItem is not ComboBoxItem flagItem)
            {
                ShowUpdateError("在庫管理フラグを選択してください。");
                return;
            }

            int flag = Convert.ToInt32(flagItem.Tag);

            var result = _stockService.UpdateStock(
                _selectedStockId, quantity, flag);

            if (!result.Success)
            {
                ShowUpdateError(result.Message);
                return;
            }

            ShowMessage(result.Message);

            ExecuteMainSearch();
            CloseInventoryUpdate();
        }

        // =========================================================
        // 在庫非表示
        // =========================================================

        private void OpenInventoryHide(StockDisplayModel stock)
        {
            _selectedStockId = stock.StId;

            ClearHideMessage();

            hide_txt_StId.Text = stock.StId.ToString();

            LoadStockForHide(stock.StId);

            modal_InventoryHide.Visibility =
                Visibility.Visible;
        }

        private void modal_InventoryHide_Backdrop_MouseLeftButtonDown(
            object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource == sender)
            {
                CloseInventoryHide();
            }
        }

        private void btn_CloseInventoryHide_Click(
            object sender, RoutedEventArgs e)
        {
            CloseInventoryHide();
        }

        private void CloseInventoryHide()
        {
            modal_InventoryHide.Visibility =
                Visibility.Collapsed;

            _selectedStockId = 0;
        }

        private void hide_txt_StId_KeyUp(
            object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                LoadStockForHideFromText();
            }
        }

        private void btn_LoadStockForHide_Click(
            object sender, RoutedEventArgs e)
        {
            LoadStockForHideFromText();
        }

        private void LoadStockForHideFromText()
        {
            if (!int.TryParse(
                hide_txt_StId.Text, out int stockId)
                || stockId <= 0)
            {
                ShowHideError("正しい在庫IDを入力してください。");
                return;
            }

            LoadStockForHide(stockId);
        }

        private void LoadStockForHide(int stockId)
        {
            var stock = _stockService.GetStockById(stockId);

            if (stock == null)
            {
                ShowHideError("対象の在庫が見つかりません。");
                return;
            }

            var display = _stockService.ToDisplayModel(stock);

            _selectedStockId = stock.StId;

            hide_txt_DisplayPrName.Text = display.PrName;
            hide_txt_DisplayMaker.Text = display.MaName;
            hide_txt_DisplayQty.Text =
                display.StQuantity.ToString();

            hide_txt_DisplayFlag.Text =
                display.FlagFormatted;
        }

        private void btn_ExecuteInventoryHide_Click(
            object sender, RoutedEventArgs e)
        {
            if (_selectedStockId <= 0)
            {
                ShowHideError("非表示にする在庫を読み込んでください。");
                return;
            }

            var answer = MessageBox.Show(
                "この在庫を非表示にしますか？",
                "在庫非表示確認",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (answer != MessageBoxResult.Yes)
                return;

            var result =
                _stockService.SetStockHiddenFlag(_selectedStockId);

            if (!result.Success)
            {
                ShowHideError(result.Message);
                return;
            }

            ShowMessage(result.Message);

            ExecuteMainSearch();
            CloseInventoryHide();
        }

        // =========================================================
        // メッセージ表示
        // =========================================================

        private void ShowMessage(string message)
        {
            MessageBox.Show(
                message,
                "在庫管理",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }

        private void ShowError(string message, Exception ex)
        {
            MessageBox.Show(
                message + "\n" + ex.Message,
                "在庫管理エラー",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }

        private void ShowUpdateError(string message)
        {
            border_UpdErrorAlert.Visibility = Visibility.Visible;
            border_UpdSuccessAlert.Visibility = Visibility.Collapsed;
            txt_UpdErrorMessage.Text = message;
        }

        private void ClearUpdateMessage()
        {
            border_UpdErrorAlert.Visibility = Visibility.Collapsed;
            border_UpdSuccessAlert.Visibility = Visibility.Collapsed;
        }

        private void ShowHideError(string message)
        {
            border_HideErrorAlert.Visibility = Visibility.Visible;
            border_HideSuccessAlert.Visibility = Visibility.Collapsed;
            txt_HideErrorMessage.Text = message;
        }

        private void ClearHideMessage()
        {
            border_HideErrorAlert.Visibility = Visibility.Collapsed;
            border_HideSuccessAlert.Visibility = Visibility.Collapsed;
        }

        private void Numeric_PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !Regex.IsMatch(e.Text, @"^[0-9]+$");
        }
    }
}
