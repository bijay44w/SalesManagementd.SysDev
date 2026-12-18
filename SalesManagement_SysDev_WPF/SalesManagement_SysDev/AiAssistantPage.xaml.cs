using System;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace SalesManagement_SysDev
{
    public partial class AiAssistantPage : UserControl
    {
        public event Action<string>? NavigationRequested;

        private readonly MainMenuAiAssistant _assistant = new();
        private readonly ObservableCollection<AiChatMessage> _messages = new();
        private MEmployee? _loggedInEmployee;

        public AiAssistantPage()
        {
            InitializeComponent();
            ic_ChatMessages.ItemsSource = _messages;
            ResetConversation();
        }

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

            ResetConversation();
        }

        private void ResetConversation()
        {
            _messages.Clear();
            _messages.Add(_assistant.GetWelcomeMessage(_loggedInEmployee));
            ScrollToBottom();
        }

        private void SendPrompt(string prompt)
        {
            string trimmed = (prompt ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                return;
            }

            _messages.Add(new AiChatMessage
            {
                IsUser = true,
                Text = trimmed
            });

            _messages.Add(_assistant.ProcessInput(trimmed, _loggedInEmployee));
            ScrollToBottom();
        }

        private void ScrollToBottom()
        {
            sv_Chat?.UpdateLayout();
            sv_Chat?.ScrollToEnd();
        }

        private void btn_BackToMainMenu_Click(object sender, RoutedEventArgs e)
        {
            NavigationRequested?.Invoke("00");
        }

        private void btn_SendAi_Click(object sender, RoutedEventArgs e)
        {
            string input = txt_AiInput.Text;
            txt_AiInput.Clear();
            SendPrompt(input);
        }

        private void btn_ClearChat_Click(object sender, RoutedEventArgs e)
        {
            ResetConversation();
        }

        private void txt_AiInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None)
            {
                e.Handled = true;
                string input = txt_AiInput.Text;
                txt_AiInput.Clear();
                SendPrompt(input);
            }
        }

        private void QuickPrompt_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string prompt)
            {
                SendPrompt(prompt);
            }
        }

        private void AiActionButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.DataContext is not AiActionButton action)
            {
                return;
            }

            if (!string.IsNullOrEmpty(action.NavigationTag))
            {
                NavigationRequested?.Invoke(action.NavigationTag);
            }
            else if (!string.IsNullOrEmpty(action.PromptCommand))
            {
                SendPrompt(action.PromptCommand);
            }
        }
    }
}
