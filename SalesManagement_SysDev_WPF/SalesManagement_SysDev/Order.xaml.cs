using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace SalesManagement_SysDev
{
    public partial class Order : UserControl
    {
        private readonly MEmployee? _loggedInEmployee;
        private readonly OrderService _orderService = new();
        private List<OrderDisplayModel> _cachedList = new();
        private List<MSalesOffice> _offices = new();
        private List<MClient> _clients = new();
        private List<MEmployee> _employees = new();
        private List<MProduct> _products = new();
        private int _selectedOrderIdForHide = 0;
        private bool _isSelectingRow = false;

        // 登録する商品の一覧
        private List<OrderItemInput> _orderItems = new();

        private class OrderItemInput
        {
            public int PrId { get; set; }
            public string PrName { get; set; } = "";
            public int Quantity { get; set; }
            public decimal UnitPrice { get; set; }
            public decimal TotalPrice => UnitPrice * Quantity;
        }

        public Order() : this(null)
        {
        }

        public Order(MEmployee? employee)
        {
            _loggedInEmployee = employee;
            InitializeComponent();
            Loaded += Order_Loaded;
        }

        private void btn_BackToMainMenu_Click(object sender, RoutedEventArgs e)
        {
            F_Home.ReturnToMainMenu(this);
        }

        private void Order_Loaded(object sender, RoutedEventArgs e)
        {
            LoadMasters();
            ExecuteSearch();
            UpdateActionButtonsState();
        }

        // =====================================================================
        // マスターデータ読み込み
        // =====================================================================
        private void LoadMasters()
        {
            _offices = _orderService.GetSalesOffices();
            _clients = _orderService.GetClients();
            _employees = _orderService.GetEmployees();
            _products = _orderService.GetProducts();

            // 検索コンボ用（先頭に「すべて」を追加）
            var searchOffices = new List<MSalesOffice>
            {
                new MSalesOffice { SoId = 0, SoName = "すべての営業所" }
            };

            searchOffices.AddRange(_offices);

            cmb_SearchOffice.ItemsSource = searchOffices;
            cmb_SearchOffice.SelectedIndex = 0;

            // 登録用コンボ
            reg_cmb_Office.ItemsSource = _offices;
            if (_offices.Count > 0)
                reg_cmb_Office.SelectedIndex = 0;

            reg_cmb_Client.ItemsSource = _clients;
            if (_clients.Count > 0)
                reg_cmb_Client.SelectedIndex = 0;

            reg_cmb_Employee.ItemsSource = _employees;
            if (_employees.Count > 0)
                reg_cmb_Employee.SelectedIndex = 0;

            reg_cmb_Product.ItemsSource = _products;
            if (_products.Count > 0)
                reg_cmb_Product.SelectedIndex = 0;

            UpdateEstimatedPrice();
        }

        // =====================================================================
        // 検索機能
        // =====================================================================
        private void ExecuteSearch()
        {
            int? orId = null;

            if (int.TryParse(txt_SearchOrId.Text.Trim(), out int id))
            {
                orId = id;
            }

            string clName = txt_SearchClName.Text.Trim();
            string emName = txt_SearchEmName.Text.Trim();

            int? soId = null;

            if (cmb_SearchOffice.SelectedValue is int sId && sId > 0)
            {
                soId = sId;
            }

            int? stateFlag = null;

            if (cmb_SearchState.SelectedItem is ComboBoxItem item
                && int.TryParse(item.Tag?.ToString(), out int state)
                && state >= 0)
            {
                stateFlag = state;
            }

            DateTime? dateFrom = dp_SearchDateFrom.SelectedDate;
            DateTime? dateTo = dp_SearchDateTo.SelectedDate;
            bool includeHidden = chk_IncludeHidden.IsChecked == true;

            var results = _orderService.SearchOrders(
                orId,
                clName,
                soId,
                emName,
                dateFrom,
                dateTo,
                stateFlag,
                includeHidden);

            _cachedList = results;

            dg_Orders.ItemsSource = _cachedList;
            txt_RecordCount.Text = $"表示件数: {_cachedList.Count} 件";

            UpdateActionButtonsState();
        }

        private void btn_Search_Click(object sender, RoutedEventArgs e)
        {
            ExecuteSearch();
        }

        private void btn_Clear_Click(object sender, RoutedEventArgs e)
        {
            txt_SearchOrId.Text = string.Empty;
            txt_SearchClName.Text = string.Empty;
            txt_SearchEmName.Text = string.Empty;

            cmb_SearchOffice.SelectedIndex = 0;
            cmb_SearchState.SelectedIndex = 0;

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
            if (_isSelectingRow)
                return;

            ExecuteSearch();
        }

        private void cmb_Filter_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (_isSelectingRow)
                return;

            if (IsLoaded)
            {
                ExecuteSearch();
            }
        }

        private void dp_Filter_SelectedDateChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (_isSelectingRow)
                return;

            if (IsLoaded)
            {
                ExecuteSearch();
            }
        }

        // =====================================================================
        // 選択行に応じたボタン状態
        // =====================================================================
        private void UpdateActionButtonsState()
        {
            var selected = dg_Orders.SelectedItem as OrderDisplayModel;
            bool hasSelection = selected != null;

            btn_DetailSelected.IsEnabled = hasSelection;
            btn_HideSelected.IsEnabled = hasSelection && selected!.OrFlag == 0;
            btn_ConfirmSelected.IsEnabled = hasSelection && selected!.OrFlag == 0 && (selected.OrStateFlag ?? 0) == 0;
        }

        private void dg_Orders_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            UpdateActionButtonsState();

            if (dg_Orders.SelectedItem is OrderDisplayModel selected)
            {
                _isSelectingRow = true;

                try
                {
                    txt_SearchOrId.Text = selected.OrId.ToString();
                    txt_SearchClName.Text = selected.ClName;
                    cmb_SearchOffice.SelectedValue = selected.SoId;
                    txt_SearchEmName.Text = selected.EmName;

                    dp_SearchDateFrom.SelectedDate = selected.OrDate;
                    dp_SearchDateTo.SelectedDate = selected.OrDate;

                    if (selected.OrStateFlag == 1)
                    {
                        cmb_SearchState.SelectedIndex = 2;
                    }
                    else if (selected.OrStateFlag == 0)
                    {
                        cmb_SearchState.SelectedIndex = 1;
                    }
                    else
                    {
                        cmb_SearchState.SelectedIndex = 0;
                    }

                    chk_IncludeHidden.IsChecked =
                        selected.OrFlag == 2;
                }
                finally
                {
                    _isSelectingRow = false;
                }
            }
        }

        private void dg_Orders_MouseDoubleClick(
            object sender,
            MouseButtonEventArgs e)
        {
            if (dg_Orders.SelectedItem is OrderDisplayModel selected)
            {
                OpenDetailModal(selected.OrId);
            }
        }

        // =====================================================================
        // 新規受注登録
        // =====================================================================
        private void btn_NewRegister_Click(
            object sender,
            RoutedEventArgs e)
        {
            reg_dp_OrDate.SelectedDate = DateTime.Today;
            reg_txt_ClCharge.Text = string.Empty;

            if (_clients.Count > 0)
                reg_cmb_Client.SelectedIndex = 0;

            if (_offices.Count > 0)
            {
                if (_loggedInEmployee != null && _offices.Any(o => o.SoId == _loggedInEmployee.SoId))
                    reg_cmb_Office.SelectedValue = _loggedInEmployee.SoId;
                else
                    reg_cmb_Office.SelectedIndex = 0;
            }

            if (_employees.Count > 0)
            {
                if (_loggedInEmployee != null && _employees.Any(emp => emp.EmId == _loggedInEmployee.EmId))
                    reg_cmb_Employee.SelectedValue = _loggedInEmployee.EmId;
                else
                    reg_cmb_Employee.SelectedIndex = 0;
            }

            if (_products.Count > 0)
                reg_cmb_Product.SelectedIndex = 0;

            reg_txt_Quantity.Text = "1";

            // 追加済み商品を初期化
            _orderItems.Clear();

            dg_RegisterItems.ItemsSource = null;
            dg_RegisterItems.ItemsSource = _orderItems;

            UpdateEstimatedPrice();

            modal_Register.Visibility = Visibility.Visible;
        }

        private void btn_CancelRegister_Click(
            object sender,
            RoutedEventArgs e)
        {
            modal_Register.Visibility = Visibility.Collapsed;
        }

        private void modal_Register_Backdrop_Click(
            object sender,
            MouseButtonEventArgs e)
        {
            modal_Register.Visibility = Visibility.Collapsed;
        }

        // =====================================================================
        // 商品選択・数量変更
        // =====================================================================
        private void reg_cmb_Product_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            UpdateEstimatedPrice();
        }

        private void reg_txt_Quantity_TextChanged(
            object sender,
            TextChangedEventArgs e)
        {
            UpdateEstimatedPrice();
        }

        // =====================================================================
        // 商品を明細一覧に追加
        // =====================================================================
        private void btn_AddOrderItem_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (reg_cmb_Product.SelectedItem is not MProduct product)
            {
                MessageBox.Show(
                    "商品を選択してください。",
                    "入力エラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            if (!int.TryParse(
                    reg_txt_Quantity.Text.Trim(),
                    out int quantity)
                || quantity <= 0)
            {
                MessageBox.Show(
                    "数量は1以上の整数を入力してください。",
                    "入力エラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            // 同じ商品を重複して追加しない
            if (_orderItems.Any(x => x.PrId == product.PrId))
            {
                MessageBox.Show(
                    "この商品はすでに追加されています。",
                    "入力エラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            _orderItems.Add(new OrderItemInput
            {
                PrId = product.PrId,
                PrName = product.PrName,
                Quantity = quantity,
                UnitPrice = product.Price
            });

            // DataGridを更新
            dg_RegisterItems.ItemsSource = null;
            dg_RegisterItems.ItemsSource = _orderItems;

            UpdateEstimatedPrice();

            // 数量を初期値に戻す
            reg_txt_Quantity.Text = "1";
        }

        // =====================================================================
        // 選択した商品を明細一覧から削除
        // =====================================================================
        private void btn_RemoveOrderItem_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (dg_RegisterItems.SelectedItem is not OrderItemInput selected)
            {
                MessageBox.Show(
                    "削除する商品を選択してください。",
                    "入力エラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            _orderItems.Remove(selected);

            dg_RegisterItems.ItemsSource = null;
            dg_RegisterItems.ItemsSource = _orderItems;

            UpdateEstimatedPrice();
        }

        // =====================================================================
        // 合計金額を更新
        // =====================================================================
        private void UpdateEstimatedPrice()
        {
            if (reg_txt_EstimatedPrice == null)
                return;

            decimal total = _orderItems.Sum(x => x.TotalPrice);

            reg_txt_EstimatedPrice.Text =
                $"合計金額: {total:N0} 円";
        }

        // =====================================================================
        // 受注登録実行（複数商品対応）
        // =====================================================================
        private void btn_ExecuteRegister_Click(
            object sender,
            RoutedEventArgs e)
        {
            // 商品明細が1件以上追加されているか確認
            if (_orderItems.Count == 0)
            {
                MessageBox.Show(
                    "受注する商品を追加してください。",
                    "入力エラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                reg_cmb_Product.Focus();
                return;
            }

            // 顧客・営業所・担当社員の選択確認
            int clId =
                reg_cmb_Client.SelectedValue is int clientId
                    ? clientId
                    : 0;

            int soId =
                reg_cmb_Office.SelectedValue is int officeId
                    ? officeId
                    : 0;

            int emId =
                reg_cmb_Employee.SelectedValue is int employeeId
                    ? employeeId
                    : 0;

            if (clId <= 0)
            {
                MessageBox.Show(
                    "顧客を選択してください。",
                    "入力エラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                reg_cmb_Client.Focus();
                return;
            }

            if (soId <= 0)
            {
                MessageBox.Show(
                    "営業所を選択してください。",
                    "入力エラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                reg_cmb_Office.Focus();
                return;
            }

            if (emId <= 0)
            {
                MessageBox.Show(
                    "担当社員を選択してください。",
                    "入力エラー",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                reg_cmb_Employee.Focus();
                return;
            }

            // 受注情報を作成
            var order = new TOrder
            {
                ClId = clId,
                ClCharge = reg_txt_ClCharge.Text.Trim(),
                SoId = soId,
                EmId = emId,
                OrDate = reg_dp_OrDate.SelectedDate ?? DateTime.Today
            };

            // 画面で追加した全商品を受注明細に変換
            var details = _orderItems.Select(item => new TOrderDetail
            {
                PrId = item.PrId,
                OrQuantity = item.Quantity,
                OrTotalPrice = item.TotalPrice
            }).ToList();

            // 受注と受注明細をまとめて登録
            var (success, message, registeredOrder) =
                _orderService.RegisterOrder(order, details);

            if (!success)
            {
                MessageBox.Show(
                    message,
                    "受注登録失敗",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            MessageBox.Show(
                message,
                "受注登録完了",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            modal_Register.Visibility = Visibility.Collapsed;

            _orderItems.Clear();
            dg_RegisterItems.ItemsSource = null;

            UpdateEstimatedPrice();
            ExecuteSearch();
        }

        // =====================================================================
        // 受注詳細確認
        // =====================================================================
        private void btn_DetailSelected_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (dg_Orders.SelectedItem is OrderDisplayModel selected)
            {
                OpenDetailModal(selected.OrId);
            }
        }

        private void OpenDetailModal(int orId)
        {
            var ord = _cachedList.FirstOrDefault(o => o.OrId == orId);

            if (ord == null)
                return;

            detail_txt_Subheader.Text =
                $"受注ID: {ord.OrId} / {ord.StateFormatted}";

            detail_txt_OrId.Text = ord.OrId.ToString();
            detail_txt_State.Text = $"{ord.StateFormatted} ({ord.FlagFormatted})";

            detail_txt_Client.Text =
                string.IsNullOrEmpty(ord.ClCharge)
                    ? ord.ClName
                    : $"{ord.ClName}（{ord.ClCharge} 様）";

            detail_txt_OfficeEmployee.Text =
                $"{ord.SoName} ｜ {ord.EmName}";

            detail_txt_Date.Text = ord.OrDateFormatted;
            detail_txt_Total.Text = ord.TotalAmountFormatted;

            var details = _orderService.GetOrderDetails(orId);
            dg_DetailItems.ItemsSource = details;

            modal_Detail.Visibility = Visibility.Visible;
        }

        private void btn_CloseDetail_Click(
            object sender,
            RoutedEventArgs e)
        {
            modal_Detail.Visibility = Visibility.Collapsed;
        }

        private void modal_Detail_Backdrop_Click(
            object sender,
            MouseButtonEventArgs e)
        {
            modal_Detail.Visibility = Visibility.Collapsed;
        }

        // =====================================================================
        // 非表示設定（論理削除）
        // =====================================================================
        private void btn_HideSelected_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (dg_Orders.SelectedItem is OrderDisplayModel selected)
            {
                _selectedOrderIdForHide = selected.OrId;

                hide_txt_TargetInfo.Text =
                    $"受注ID: {selected.OrId} ／ 顧客: {selected.ClName} (金額: {selected.TotalAmountFormatted})";

                hide_txt_Reason.Text = "受注取消による非表示設定";

                modal_Hide.Visibility = Visibility.Visible;
                hide_txt_Reason.Focus();
            }
        }

        // =====================================================================
        // 8.5 受注確定処理（注文管理へ送信）
        // =====================================================================
        private void btn_ConfirmSelected_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (dg_Orders.SelectedItem is not OrderDisplayModel selected)
            {
                MessageBox.Show("確定する受注を選択してください。", "確認", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (selected.OrFlag != 0)
            {
                MessageBox.Show("非表示の受注は確定できません。", "確認", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if ((selected.OrStateFlag ?? 0) == 1)
            {
                MessageBox.Show("この受注はすでに確定済みです。", "確認", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var confirm = MessageBox.Show(
                $"受注ID「{selected.OrId}」（顧客: {selected.ClName}）を確定しますか？\n\n" +
                "・受注状態フラグを 1 (確定済) に更新します。\n" +
                "・注文テーブル (注文管理) にレコードを作成します。",
                "受注確定確認",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes)
                return;

            var (success, message) = _orderService.ConfirmOrder(selected.OrId);
            if (success)
            {
                MessageBox.Show(message, "受注確定完了", MessageBoxButton.OK, MessageBoxImage.Information);
                ExecuteSearch();
            }
            else
            {
                MessageBox.Show(message, "受注確定エラー", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void btn_CancelHide_Click(
            object sender,
            RoutedEventArgs e)
        {
            modal_Hide.Visibility = Visibility.Collapsed;
        }

        private void modal_Hide_Backdrop_Click(
            object sender,
            MouseButtonEventArgs e)
        {
            modal_Hide.Visibility = Visibility.Collapsed;
        }

        private void btn_ExecuteHide_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (_selectedOrderIdForHide <= 0)
                return;

            string reason = hide_txt_Reason.Text.Trim();

            var (success, message) =
                _orderService.HideOrder(_selectedOrderIdForHide, reason);

            if (success)
            {
                MessageBox.Show(
                    message,
                    "非表示設定完了",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                modal_Hide.Visibility = Visibility.Collapsed;
                ExecuteSearch();
            }
            else
            {
                MessageBox.Show(
                    message,
                    "処理失敗",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }
    }
}