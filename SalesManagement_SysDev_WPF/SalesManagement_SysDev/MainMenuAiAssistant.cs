using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace SalesManagement_SysDev
{
    public class AiActionButton
    {
        public string Label { get; set; } = string.Empty;
        public string? NavigationTag { get; set; }
        public string? PromptCommand { get; set; }
    }

    public class AiChatMessage
    {
        public bool IsUser { get; set; }
        public string Sender => IsUser ? "あなた" : "システムAI";
        public string Text { get; set; } = string.Empty;
        public string Timestamp { get; set; } = DateTime.Now.ToString("HH:mm");
        public List<AiActionButton> Actions { get; set; } = new();
    }

    /// <summary>
    /// 販売管理システム全体を理解し、案内・検索・ナビゲーション・自動ボット操作を実行するAIアシスタント。
    /// </summary>
    public class MainMenuAiAssistant
    {
        private static readonly (string Tag, string Name, string[] Keywords, string Summary)[] Modules =
        {
            ("03", "顧客管理", new[] { "顧客", "取引先", "customer", "client" },
                "顧客の登録・更新・検索・非表示(Flag 0→2)を行います。顧客名は全角、電話番号は半角数字とハイフンが必要です。"),
            ("04", "商品管理", new[] { "商品", "製品", "product", "item" },
                "商品の登録・更新・検索・非表示を行います。登録時に初期在庫(数量0)が自動作成されます。"),
            ("05", "在庫管理", new[] { "在庫", "ストック", "stock", "inventory" },
                "商品ごとの現在在庫数を確認・更新します。出荷確定や出庫確定で自動減算されます。"),
            ("06", "社員管理", new[] { "社員", "スタッフ", "従業員", "employee", "staff" },
                "社員の登録・更新・検索・非表示を行います。社員IDはシーケンス(Seq_EmployeeId)で採番され、氏名は全角文字が必須です。"),
            ("07", "売上管理", new[] { "売上", "セールス", "sales", "sale" },
                "売上データおよび売上明細の登録・更新・検索・非表示を行います。"),
            ("08", "受注管理", new[] { "受注", "order" },
                "顧客からの受注と受注明細を管理します。確定(OrStateFlag=1)すると注文/出庫/出荷フローへ進みます。"),
            ("09", "注文管理", new[] { "注文", "chumon" },
                "受注に基づく注文データ(T_Chumon)と明細の確認・確定を行います。"),
            ("10", "発注管理", new[] { "発注", "仕入", "purchase" },
                "メーカーへの発注(T_Hattyu)を管理します。発注確定後、入庫管理で在庫が増えます。"),
            ("11", "入庫管理", new[] { "入庫", "receiving", "warehousing" },
                "発注された商品の入庫処理を行い、在庫数を加算します。"),
            ("12", "出庫管理", new[] { "出庫", "shipping", "syukko" },
                "受注に対する倉庫からの出庫処理を行います。出庫確定時に在庫が引き落とされます。"),
            ("13", "入荷管理", new[] { "入荷", "arrival" },
                "出庫済み商品の入荷確認処理を行います。"),
            ("14", "出荷管理", new[] { "出荷", "配送", "shipment" },
                "顧客への出荷処理を行います。同一受注の重複出荷登録は禁止されており、確定時に在庫不足チェックと減算(未出庫時)を行います。")
        };

        public AiChatMessage GetWelcomeMessage(MEmployee? employee)
        {
            string userName = employee?.EmName ?? "管理者";
            return new AiChatMessage
            {
                IsUser = false,
                Text =
                    $"こんにちは、{userName} さん！私は「販売在庫管理システム AIアシスタント & 自動操作ボット」です。\n" +
                    "全12業務（顧客・商品・在庫・社員・売上・受注・注文・発注・入庫・出庫・入荷・出荷）の仕様・操作方法・DB状態を把握しており、ここからデータの検索・自動診断・登録/更新・各画面への移動を行えます。\n\n" +
                    "上のクイックボタンまたは下の入力欄からいつでも話しかけてください。",
                Actions = new List<AiActionButton>
                {
                    new() { Label = "🤖 自動ボット診断", PromptCommand = "自動チェック実行" },
                    new() { Label = "📊 システム状況を確認", PromptCommand = "システム状況サマリー" },
                    new() { Label = "⚠️ 在庫不足チェック", PromptCommand = "在庫不足チェック" },
                    new() { Label = "🧭 業務フロー案内", PromptCommand = "業務フローを教えて" }
                }
            };
        }

        public AiChatMessage ProcessInput(string rawInput, MEmployee? currentEmployee = null)
        {
            string input = (rawInput ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(input))
            {
                return new AiChatMessage
                {
                    IsUser = false,
                    Text = "質問や実行したい操作を入力してください。例：「自動チェック実行」「システム状況」「在庫不足」「顧客検索 山田」「受注管理を開いて」"
                };
            }

            string lower = input.ToLowerInvariant();

            if (TryExecuteAction(input, currentEmployee, out var actionResponse))
            {
                return actionResponse;
            }

            if (ContainsAny(lower, "自動チェック", "自動診断", "ボット", "bot", "diagnos", "auto"))
            {
                return BuildAutoBotDiagnostics(currentEmployee);
            }

            if (ContainsAny(lower, "ログアウト", "終了", "exit", "logout"))
            {
                return new AiChatMessage
                {
                    IsUser = false,
                    Text = "ログアウトしてログイン画面に戻りますか？下のボタンから実行できます。",
                    Actions = new List<AiActionButton>
                    {
                        new() { Label = "🚪 ログアウトする", NavigationTag = "EXIT" }
                    }
                };
            }

            if (ContainsAny(lower, "プロフィール", "ユーザー情報", "profile"))
            {
                return new AiChatMessage
                {
                    IsUser = false,
                    Text = "ログイン中のアカウント情報を開きます。",
                    Actions = new List<AiActionButton>
                    {
                        new() { Label = "👤 プロフィールを開く", NavigationTag = "PROFILE" }
                    }
                };
            }

            if (ContainsAny(lower, "サマリー", "状況", "ダッシュボード", "件数", "summary", "status", "stats"))
            {
                return BuildSystemSummary();
            }

            if (ContainsAny(lower, "在庫不足", "欠品", "少ない", "low stock", "out of stock"))
            {
                return BuildLowStockReport();
            }

            if (ContainsAny(lower, "未確定", "pending", "未出荷", "未処理"))
            {
                return BuildPendingReport();
            }

            if (ContainsAny(lower, "業務フロー", "流れ", "使い方", "ヘルプ", "できること", "コマンド", "help", "workflow", "guide"))
            {
                return BuildWorkflowAndHelpMessage();
            }

            if (TryHandleQuery(input, lower, out var queryResponse))
            {
                return queryResponse;
            }

            if (ContainsAny(lower, "開", "移動", "画面", "ページ", "open", "go to", "show"))
            {
                var matched = FindMatchingModule(lower);
                if (matched.HasValue)
                {
                    var m = matched.Value;
                    return new AiChatMessage
                    {
                        IsUser = false,
                        Text = $"「{m.Name}」画面を開きます。\n概要: {m.Summary}",
                        Actions = new List<AiActionButton>
                        {
                            new() { Label = $"📂 {m.Name}を開く", NavigationTag = m.Tag }
                        }
                    };
                }
            }

            var moduleInfo = FindMatchingModule(lower);
            if (moduleInfo.HasValue)
            {
                var m = moduleInfo.Value;
                return new AiChatMessage
                {
                    IsUser = false,
                    Text =
                        $"【{m.Name}（画面コード: {m.Tag}）】\n{m.Summary}\n\n" +
                        $"直接操作したい場合は画面を開くか、検索コマンド（例:「{m.Name.Replace("管理", "")}一覧」）をお試しください。",
                    Actions = new List<AiActionButton>
                    {
                        new() { Label = $"📂 {m.Name}を開く", NavigationTag = m.Tag },
                        new() { Label = $"🔍 {m.Name.Replace("管理", "")}一覧を表示", PromptCommand = $"{m.Name.Replace("管理", "")}一覧" }
                    }
                };
            }

            return new AiChatMessage
            {
                IsUser = false,
                Text =
                    $"「{input}」についてですね。以下のような質問・操作に対応しています：\n" +
                    "• 自動診断：「自動チェック実行」\n" +
                    "• 状況確認：「システム状況」「在庫不足チェック」「未確定の受注・出荷」\n" +
                    "• データ検索：「顧客検索 ○○」「商品検索 ○○」「社員一覧」「受注一覧」「出荷一覧」\n" +
                    "• 画面移動：「顧客管理を開いて」「出荷管理へ」「在庫画面」\n" +
                    "• 直接実行：「顧客登録 名前=○○ 電話=06-1234-5678 営業所=1」「在庫更新 在庫ID=1 数量=50」「出荷確定 出荷ID=4001」",
                Actions = new List<AiActionButton>
                {
                    new() { Label = "🤖 自動ボット診断", PromptCommand = "自動チェック実行" },
                    new() { Label = "📊 システム状況", PromptCommand = "システム状況サマリー" },
                    new() { Label = "❓ できること一覧", PromptCommand = "できること一覧" }
                }
            };
        }

        private AiChatMessage BuildAutoBotDiagnostics(MEmployee? currentEmployee)
        {
            try
            {
                using var ctx = new SalesManagementContext();
                int lowSafetyStock = ctx.TStocks
                    .Include(s => s.Pr)
                    .Count(s => s.StFlag == 0 && s.Pr.PrFlag == 0 && s.StQuantity <= s.Pr.PrSafetyStock);
                int pendingOrders = ctx.TOrders.Count(o => o.OrFlag == 0 && (o.OrStateFlag == null || o.OrStateFlag == 0));
                int pendingChumon = ctx.TChumons.Count(c => c.ChFlag == 0 && (c.ChStateFlag == null || c.ChStateFlag == 0));
                int pendingSyukko = ctx.TSyukkos.Count(s => s.SyFlag == 0 && (s.SyStateFlag == null || s.SyStateFlag == 0));
                int pendingArrival = ctx.TArrivals.Count(a => a.ArFlag == 0 && (a.ArStateFlag == null || a.ArStateFlag == 0));
                int pendingShipments = ctx.TShipments.Count(s => s.ShFlag == 0 && (s.ShStateFlag == null || s.ShStateFlag == 0));
                int pendingHattyu = ctx.THattyus.Count(h => h.HaFlag == 0 && (h.WaWarehouseFlag == null || h.WaWarehouseFlag == 0));
                int pendingWarehousing = ctx.TWarehousings.Count(w => w.WaFlag == 0 && (w.WaShelfFlag == null || w.WaShelfFlag == 0));

                var sb = new StringBuilder();
                sb.AppendLine("🤖 【自動ボット全業務診断レポート】");
                sb.AppendLine($"• 安全在庫アラート: {lowSafetyStock} 件");
                sb.AppendLine($"• 未確定 受注: {pendingOrders} 件 / 注文: {pendingChumon} 件");
                sb.AppendLine($"• 未処理 出庫: {pendingSyukko} 件 / 入荷: {pendingArrival} 件 / 出荷: {pendingShipments} 件");
                sb.AppendLine($"• 未入庫 発注: {pendingHattyu} 件 / 未棚入 入庫: {pendingWarehousing} 件");
                sb.AppendLine("\n必要な画面へ下のボタンからすぐ移動できます。");

                var actions = new List<AiActionButton>();
                if (lowSafetyStock > 0 && RoleHelper.CanAccessModule(currentEmployee, "05"))
                    actions.Add(new AiActionButton { Label = "⚠️ 在庫管理を開く", NavigationTag = "05" });
                if (pendingOrders > 0 && RoleHelper.CanAccessModule(currentEmployee, "08"))
                    actions.Add(new AiActionButton { Label = "📝 受注管理を開く", NavigationTag = "08" });
                if (pendingShipments > 0 && RoleHelper.CanAccessModule(currentEmployee, "14"))
                    actions.Add(new AiActionButton { Label = "🚚 出荷管理を開く", NavigationTag = "14" });
                if (pendingHattyu > 0 && RoleHelper.CanAccessModule(currentEmployee, "10"))
                    actions.Add(new AiActionButton { Label = "🛒 発注管理を開く", NavigationTag = "10" });
                if (actions.Count == 0)
                    actions.Add(new AiActionButton { Label = "📊 システム状況サマリー", PromptCommand = "システム状況サマリー" });

                return new AiChatMessage
                {
                    IsUser = false,
                    Text = sb.ToString().TrimEnd(),
                    Actions = actions
                };
            }
            catch (Exception ex)
            {
                return new AiChatMessage
                {
                    IsUser = false,
                    Text = $"自動診断中にエラーが発生しました: {ex.Message}"
                };
            }
        }

        private AiChatMessage BuildSystemSummary()
        {
            try
            {
                using var ctx = new SalesManagementContext();
                int clientCount = ctx.MClients.Count(c => c.ClFlag != 2);
                int productCount = ctx.MProducts.Count(p => p.PrFlag != 2);
                int employeeCount = ctx.MEmployees.Count(e => e.EmFlag != 2);
                int lowStockCount = ctx.TStocks.Count(s => s.StFlag == 0 && s.StQuantity <= 10);
                int pendingOrders = ctx.TOrders.Count(o => o.OrFlag != 2 && (o.OrStateFlag == null || o.OrStateFlag == 0));
                int pendingShipments = ctx.TShipments.Count(s => s.ShFlag != 2 && (s.ShStateFlag == null || s.ShStateFlag == 0));
                int salesCount = ctx.TSales.Count(s => s.SaFlag != 2);

                return new AiChatMessage
                {
                    IsUser = false,
                    Text =
                        "📊 【現在のシステム状況（リアルタイムDB集計）】\n" +
                        $"• 有効顧客数: {clientCount} 件\n" +
                        $"• 有効商品数: {productCount} 件（うち在庫10個以下: {lowStockCount} 件）\n" +
                        $"• 在籍社員数: {employeeCount} 名\n" +
                        $"• 未確定受注: {pendingOrders} 件\n" +
                        $"• 未確定出荷: {pendingShipments} 件\n" +
                        $"• 登録売上数: {salesCount} 件",
                    Actions = new List<AiActionButton>
                    {
                        new() { Label = "⚠️ 在庫不足を確認", PromptCommand = "在庫不足チェック" },
                        new() { Label = "📦 未確定データ確認", PromptCommand = "未確定の受注・出荷" },
                        new() { Label = "📂 受注管理を開く", NavigationTag = "08" },
                        new() { Label = "📂 出荷管理を開く", NavigationTag = "14" }
                    }
                };
            }
            catch (Exception ex)
            {
                return new AiChatMessage
                {
                    IsUser = false,
                    Text = $"DB集計中にエラーが発生しました: {ex.Message}"
                };
            }
        }

        private AiChatMessage BuildLowStockReport()
        {
            var stockService = new StockService();
            var lowStocks = stockService.GetAllStocks(includeHidden: false)
                .Where(s => s.StQuantity <= 10)
                .OrderBy(s => s.StQuantity)
                .Take(10)
                .ToList();

            if (lowStocks.Count == 0)
            {
                return new AiChatMessage
                {
                    IsUser = false,
                    Text = "✅ 在庫が10個以下の商品はありません。すべての在庫が十分にあります。",
                    Actions = new List<AiActionButton>
                    {
                        new() { Label = "📂 在庫管理を開く", NavigationTag = "05" }
                    }
                };
            }

            var sb = new StringBuilder();
            sb.AppendLine($"⚠️ 【在庫不足・要注意リスト（10個以下・上位{lowStocks.Count}件）】");
            foreach (var s in lowStocks)
            {
                sb.AppendLine($"• 在庫ID:{s.StId} | 商品ID:{s.PrId} {s.PrName} → 残数: {s.StQuantity} 個");
            }
            sb.AppendLine("\nここから数量を更新するには: 「在庫更新 在庫ID=○○ 数量=50」と入力してください。");

            return new AiChatMessage
            {
                IsUser = false,
                Text = sb.ToString().TrimEnd(),
                Actions = new List<AiActionButton>
                {
                    new() { Label = "📂 在庫管理を開く", NavigationTag = "05" },
                    new() { Label = "📂 発注管理を開く", NavigationTag = "10" }
                }
            };
        }

        private AiChatMessage BuildPendingReport()
        {
            var orderService = new OrderService();
            var shipmentService = new ShipmentService();

            var pendingOrders = orderService.GetAllOrders(includeHidden: false)
                .Where(o => o.OrStateFlag != 1)
                .Take(5)
                .ToList();

            var pendingShipments = shipmentService.GetAllShipments(includeHidden: false)
                .Where(s => s.ShStateFlag != 1)
                .Take(5)
                .ToList();

            var sb = new StringBuilder();
            sb.AppendLine("📦 【未確定の受注・出荷（各最大5件）】");
            sb.AppendLine($"[未確定受注: {pendingOrders.Count}件表示]");
            foreach (var o in pendingOrders)
            {
                sb.AppendLine($"  • 受注ID:{o.OrId} | 顧客:{o.ClName} | 受注日:{o.OrDateFormatted}");
            }
            if (pendingOrders.Count == 0) sb.AppendLine("  （なし）");

            sb.AppendLine($"\n[未確定出荷: {pendingShipments.Count}件表示]");
            foreach (var s in pendingShipments)
            {
                sb.AppendLine($"  • 出荷ID:{s.ShId} | 受注ID:{s.OrId} | 顧客:{s.ClName}");
            }
            if (pendingShipments.Count == 0) sb.AppendLine("  （なし）");

            if (pendingShipments.Count > 0)
            {
                sb.AppendLine($"\n例: 「出荷確定 出荷ID={pendingShipments[0].ShId}」でここから出荷確定できます。");
            }

            return new AiChatMessage
            {
                IsUser = false,
                Text = sb.ToString().TrimEnd(),
                Actions = new List<AiActionButton>
                {
                    new() { Label = "📂 受注管理を開く", NavigationTag = "08" },
                    new() { Label = "📂 出荷管理を開く", NavigationTag = "14" }
                }
            };
        }

        private AiChatMessage BuildWorkflowAndHelpMessage()
        {
            return new AiChatMessage
            {
                IsUser = false,
                Text =
                    "🧭 【販売在庫管理システム 全体業務フロー & AIできること】\n\n" +
                    "1. マスタ整備: 顧客管理(03) / 商品管理(04) / 社員管理(06)\n" +
                    "2. 販売フロー: 受注管理(08) → 注文管理(09) → 出庫管理(12:在庫減算) → 入荷管理(13) → 出荷管理(14:未出庫時は在庫減算) → 売上管理(07)\n" +
                    "3. 仕入フロー: 発注管理(10) → 入庫管理(11:在庫加算) → 在庫管理(05)\n\n" +
                    "💡 このAIチャットでできること:\n" +
                    "• 自動診断: 「自動チェック実行」\n" +
                    "• 検索/確認: 「顧客検索 ○○」「商品検索 ○○」「在庫一覧」「社員一覧」「受注一覧」「出荷一覧」「売上一覧」\n" +
                    "• 画面移動: 「顧客管理を開いて」「発注管理へ」など\n" +
                    "• 直接登録/更新: \n" +
                    "  - 「顧客登録 名前=山田商事 電話=06-1234-5678 営業所=1」\n" +
                    "  - 「社員登録 名前=山田太郎 電話=090-1234-5678 営業所=1 役職=1」\n" +
                    "  - 「在庫更新 在庫ID=1 数量=50」\n" +
                    "  - 「出荷確定 出荷ID=4001」",
                Actions = new List<AiActionButton>
                {
                    new() { Label = "📂 顧客管理", NavigationTag = "03" },
                    new() { Label = "📂 商品管理", NavigationTag = "04" },
                    new() { Label = "📂 在庫管理", NavigationTag = "05" },
                    new() { Label = "📂 受注管理", NavigationTag = "08" },
                    new() { Label = "📂 出荷管理", NavigationTag = "14" }
                }
            };
        }

        private bool TryHandleQuery(string input, string lower, out AiChatMessage response)
        {
            string keyword = ExtractQueryKeyword(input);

            if (ContainsAny(lower, "顧客一覧", "顧客検索", "client", "customer") && ContainsAny(lower, "一覧", "検索", "探", "list", "search", "find", "見"))
            {
                var svc = new ClientService();
                var list = string.IsNullOrEmpty(keyword)
                    ? svc.GetAllClients(false)
                    : svc.SearchClients(clName: keyword, includeHidden: false);
                var top = list.Take(8).ToList();
                var sb = new StringBuilder($"👥 顧客検索結果（全{list.Count}件中 {top.Count}件表示）:\n");
                foreach (var c in top)
                    sb.AppendLine($"• ID:{c.ClId} | {c.ClName} | TEL:{c.ClPhone}");
                if (top.Count == 0) sb.AppendLine("（該当なし）");
                response = new AiChatMessage
                {
                    IsUser = false,
                    Text = sb.ToString().TrimEnd(),
                    Actions = new List<AiActionButton> { new() { Label = "📂 顧客管理を開く", NavigationTag = "03" } }
                };
                return true;
            }

            if (ContainsAny(lower, "商品一覧", "商品検索", "product") && ContainsAny(lower, "一覧", "検索", "探", "list", "search", "find", "見"))
            {
                var svc = new ProductService();
                var list = string.IsNullOrEmpty(keyword)
                    ? svc.GetAllProducts(false)
                    : svc.SearchProducts(prName: keyword, includeHidden: false);
                var top = list.Take(8).ToList();
                var sb = new StringBuilder($"📦 商品検索結果（全{list.Count}件中 {top.Count}件表示）:\n");
                foreach (var p in top)
                    sb.AppendLine($"• ID:{p.PrId} | {p.PrName} | 単価:¥{p.Price:N0}");
                if (top.Count == 0) sb.AppendLine("（該当なし）");
                response = new AiChatMessage
                {
                    IsUser = false,
                    Text = sb.ToString().TrimEnd(),
                    Actions = new List<AiActionButton> { new() { Label = "📂 商品管理を開く", NavigationTag = "04" } }
                };
                return true;
            }

            if (ContainsAny(lower, "在庫一覧", "在庫検索", "在庫確認", "stock") && ContainsAny(lower, "一覧", "検索", "確認", "list", "search", "check", "見"))
            {
                var svc = new StockService();
                var list = string.IsNullOrEmpty(keyword)
                    ? svc.GetAllStocks(false)
                    : svc.SearchStocks(prName: keyword, includeHidden: false);
                var top = list.Take(8).ToList();
                var sb = new StringBuilder($"📊 在庫状況（全{list.Count}件中 {top.Count}件表示）:\n");
                foreach (var s in top)
                    sb.AppendLine($"• 在庫ID:{s.StId} | {s.PrName} | 数量:{s.StQuantity}");
                if (top.Count == 0) sb.AppendLine("（該当なし）");
                response = new AiChatMessage
                {
                    IsUser = false,
                    Text = sb.ToString().TrimEnd(),
                    Actions = new List<AiActionButton> { new() { Label = "📂 在庫管理を開く", NavigationTag = "05" } }
                };
                return true;
            }

            if (ContainsAny(lower, "社員一覧", "社員検索", "employee") && ContainsAny(lower, "一覧", "検索", "探", "list", "search", "見"))
            {
                var svc = new EmployeeService();
                var list = string.IsNullOrEmpty(keyword)
                    ? svc.GetAllEmployees(false)
                    : svc.SearchEmployees(name: keyword, includeHidden: false);
                var top = list.Take(8).ToList();
                var sb = new StringBuilder($"🧑‍💼 社員一覧（全{list.Count}件中 {top.Count}件表示）:\n");
                foreach (var e in top)
                    sb.AppendLine($"• ID:{e.EmId} | {e.EmName} | {e.SoName} / {e.PoName}");
                if (top.Count == 0) sb.AppendLine("（該当なし）");
                response = new AiChatMessage
                {
                    IsUser = false,
                    Text = sb.ToString().TrimEnd(),
                    Actions = new List<AiActionButton> { new() { Label = "📂 社員管理を開く", NavigationTag = "06" } }
                };
                return true;
            }

            if (ContainsAny(lower, "受注一覧", "受注検索") || (lower.Contains("order") && ContainsAny(lower, "list", "search")))
            {
                var svc = new OrderService();
                var list = svc.GetAllOrders(false);
                var top = list.Take(8).ToList();
                var sb = new StringBuilder($"📝 受注一覧（全{list.Count}件中 {top.Count}件表示）:\n");
                foreach (var o in top)
                    sb.AppendLine($"• 受注ID:{o.OrId} | {o.ClName} | {o.OrDateFormatted} | {o.StateFormatted}");
                response = new AiChatMessage
                {
                    IsUser = false,
                    Text = sb.ToString().TrimEnd(),
                    Actions = new List<AiActionButton> { new() { Label = "📂 受注管理を開く", NavigationTag = "08" } }
                };
                return true;
            }

            if (ContainsAny(lower, "出荷一覧", "出荷検索") || (lower.Contains("shipment") && ContainsAny(lower, "list", "search")))
            {
                var svc = new ShipmentService();
                var list = svc.GetAllShipments(false);
                var top = list.Take(8).ToList();
                var sb = new StringBuilder($"🚚 出荷一覧（全{list.Count}件中 {top.Count}件表示）:\n");
                foreach (var s in top)
                    sb.AppendLine($"• 出荷ID:{s.ShId} | 受注ID:{s.OrId} | {s.ClName} | {s.StateFormatted}");
                response = new AiChatMessage
                {
                    IsUser = false,
                    Text = sb.ToString().TrimEnd(),
                    Actions = new List<AiActionButton> { new() { Label = "📂 出荷管理を開く", NavigationTag = "14" } }
                };
                return true;
            }

            if (ContainsAny(lower, "売上一覧", "売上検索") || (lower.Contains("sales") && ContainsAny(lower, "list", "search")))
            {
                var svc = new SalesService();
                var list = svc.GetAllSales(false);
                var top = list.Take(8).ToList();
                var sb = new StringBuilder($"💰 売上一覧（全{list.Count}件中 {top.Count}件表示）:\n");
                foreach (var s in top)
                    sb.AppendLine($"• 売上ID:{s.SaId} | {s.ClName} | {s.SaDateFormatted} | 合計:¥{s.TotalAmount:N0}");
                response = new AiChatMessage
                {
                    IsUser = false,
                    Text = sb.ToString().TrimEnd(),
                    Actions = new List<AiActionButton> { new() { Label = "📂 売上管理を開く", NavigationTag = "07" } }
                };
                return true;
            }

            response = null!;
            return false;
        }

        private bool TryExecuteAction(string input, MEmployee? currentEmployee, out AiChatMessage response)
        {
            var kv = ParseKeyValues(input);

            if (input.StartsWith("顧客登録", StringComparison.OrdinalIgnoreCase))
            {
                var svc = new ClientService();
                var offices = svc.GetSalesOffices();
                string? name = GetVal(kv, "名前", "顧客名", "name");
                string? phone = GetVal(kv, "電話", "tel", "phone");
                string? address = GetVal(kv, "住所", "address") ?? "大阪府大阪市北区";
                string? postal = GetVal(kv, "郵便", "郵便番号", "postal") ?? "5300001";
                int soId = ParseInt(GetVal(kv, "営業所", "soid"), offices.FirstOrDefault()?.SoId ?? 1);

                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(phone))
                {
                    response = new AiChatMessage
                    {
                        IsUser = false,
                        Text = "顧客登録には「名前（全角）」と「電話（半角数字とハイフン）」が必要です。\n例: 顧客登録 名前=山田商事 電話=06-1234-5678 営業所=1"
                    };
                    return true;
                }

                var (ok, msg, created) = svc.RegisterClient(new MClient
                {
                    ClName = name,
                    ClPhone = phone,
                    ClAddress = address,
                    ClPostal = postal,
                    ClFax = phone,
                    SoId = soId
                });

                response = new AiChatMessage
                {
                    IsUser = false,
                    Text = ok ? $"✅ 顧客を登録しました（顧客ID: {created?.ClId} / {name}）。\n{msg}" : $"❌ 登録できませんでした: {msg}",
                    Actions = new List<AiActionButton> { new() { Label = "📂 顧客管理で確認", NavigationTag = "03" } }
                };
                return true;
            }

            if (input.StartsWith("社員登録", StringComparison.OrdinalIgnoreCase))
            {
                var svc = new EmployeeService();
                var offices = svc.GetSalesOffices();
                var positions = svc.GetPositions();
                string? name = GetVal(kv, "名前", "氏名", "社員名", "name");
                string? phone = GetVal(kv, "電話", "tel", "phone");
                int soId = ParseInt(GetVal(kv, "営業所", "soid"), offices.FirstOrDefault()?.SoId ?? 1);
                int poId = ParseInt(GetVal(kv, "役職", "poid"), positions.FirstOrDefault()?.PoId ?? 1);

                if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(phone))
                {
                    response = new AiChatMessage
                    {
                        IsUser = false,
                        Text = "社員登録には「名前（全角）」と「電話（半角数字とハイフン）」が必要です。\n例: 社員登録 名前=山田太郎 電話=090-1234-5678 営業所=1 役職=1"
                    };
                    return true;
                }

                var (ok, msg, created) = svc.RegisterEmployee(new MEmployee
                {
                    EmName = name,
                    EmPhone = phone,
                    SoId = soId,
                    PoId = poId,
                    EmHiredate = DateTime.Today,
                    EmPassword = GetVal(kv, "パスワード", "pass") ?? "1234"
                });

                response = new AiChatMessage
                {
                    IsUser = false,
                    Text = ok ? $"✅ 社員を登録しました（社員ID: {created?.EmId} / {name}）。" : $"❌ 社員登録に失敗しました: {msg}",
                    Actions = new List<AiActionButton> { new() { Label = "📂 社員管理で確認", NavigationTag = "06" } }
                };
                return true;
            }

            if (input.StartsWith("在庫更新", StringComparison.OrdinalIgnoreCase))
            {
                int stId = ParseInt(GetVal(kv, "在庫id", "stid", "id"), 0);
                int qty = ParseInt(GetVal(kv, "数量", "qty", "quantity"), -1);
                if (stId <= 0 || qty < 0)
                {
                    response = new AiChatMessage
                    {
                        IsUser = false,
                        Text = "在庫更新の形式: 「在庫更新 在庫ID=1 数量=50」"
                    };
                    return true;
                }

                var svc = new StockService();
                var (ok, msg) = svc.UpdateStock(stId, qty, 0);
                response = new AiChatMessage
                {
                    IsUser = false,
                    Text = ok ? $"✅ {msg}" : $"❌ {msg}",
                    Actions = new List<AiActionButton> { new() { Label = "📂 在庫管理で確認", NavigationTag = "05" } }
                };
                return true;
            }

            if (input.StartsWith("出荷確定", StringComparison.OrdinalIgnoreCase))
            {
                int shId = ParseInt(GetVal(kv, "出荷id", "shid", "id"), 0);
                if (shId <= 0)
                {
                    response = new AiChatMessage
                    {
                        IsUser = false,
                        Text = "出荷確定の形式: 「出荷確定 出荷ID=4001」"
                    };
                    return true;
                }

                var svc = new ShipmentService();
                var (ok, msg) = svc.UpdateShipment(shId, currentEmployee?.EmId, DateTime.Today, stateFlag: 1);
                response = new AiChatMessage
                {
                    IsUser = false,
                    Text = ok ? $"✅ {msg}" : $"❌ {msg}",
                    Actions = new List<AiActionButton> { new() { Label = "📂 出荷管理で確認", NavigationTag = "14" } }
                };
                return true;
            }

            response = null!;
            return false;
        }

        private static (string Tag, string Name, string[] Keywords, string Summary)? FindMatchingModule(string lower)
        {
            foreach (var m in Modules)
            {
                if (m.Keywords.Any(k => lower.Contains(k, StringComparison.OrdinalIgnoreCase)))
                {
                    return m;
                }
            }
            return null;
        }

        private static bool ContainsAny(string text, params string[] terms)
        {
            return terms.Any(t => text.Contains(t, StringComparison.OrdinalIgnoreCase));
        }

        private static string ExtractQueryKeyword(string input)
        {
            return Regex.Replace(input, @"^(顧客検索|顧客一覧|商品検索|商品一覧|在庫検索|在庫一覧|在庫確認|社員検索|社員一覧|client|product|stock|employee|search|list)\s*[:=]?\s*", "", RegexOptions.IgnoreCase).Trim();
        }

        private static Dictionary<string, string> ParseKeyValues(string input)
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in Regex.Matches(input, @"([^\s=：:]+)\s*[=：:]\s*([^\s]+)"))
            {
                dict[m.Groups[1].Value.Trim()] = m.Groups[2].Value.Trim();
            }
            return dict;
        }

        private static string? GetVal(Dictionary<string, string> kv, params string[] keys)
        {
            foreach (var k in keys)
            {
                if (kv.TryGetValue(k, out var val)) return val;
            }
            return null;
        }

        private static int ParseInt(string? text, int fallback)
        {
            return int.TryParse(text, out int val) ? val : fallback;
        }
    }
}
