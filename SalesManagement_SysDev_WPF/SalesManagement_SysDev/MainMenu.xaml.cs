using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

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

        public MainMenu()
        {
            InitializeComponent();
            lbl_LogonDate.Text = DateTime.Now.ToString("yyyy/MM/dd HH:mm");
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
            hdr_PurchaseFlowSection.Visibility =
                (role == SystemRole.Admin || role == SystemRole.Logistics)
                ? Visibility.Visible
                : Visibility.Collapsed;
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
