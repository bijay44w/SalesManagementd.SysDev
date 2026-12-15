using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;

namespace SalesManagement_SysDev
{
    /// <summary>
    /// 受注一覧・検索結果の画面表示用モデル//
    /// </summary>
    public class OrderDisplayModel
    {
        public int OrId { get; set; }
        public int ClId { get; set; }
        public string ClName { get; set; } = string.Empty;
        public string ClCharge { get; set; } = string.Empty;
        public int SoId { get; set; }
        public string SoName { get; set; } = string.Empty;
        public int EmId { get; set; }
        public string EmName { get; set; } = string.Empty;
        public DateTime OrDate { get; set; }
        public string OrDateFormatted => OrDate.ToString("yyyy/MM/dd");
        public decimal TotalAmount { get; set; }
        public string TotalAmountFormatted => $"{TotalAmount:N0} 円";
        public int DetailCount { get; set; }
        public int? OrStateFlag { get; set; }
        public string StateFormatted => OrStateFlag switch
        {
            1 => "確定済",
            _ => "未確定"
        };
        public int OrFlag { get; set; }
        public string FlagFormatted => OrFlag switch
        {
            0 => "表示中",
            2 => "非表示",
            _ => $"その他({OrFlag})"
        };
        public string? OrHidden { get; set; }
    }

    /// <summary>
    /// 受注明細の画面表示用モデル
    /// </summary>
    public class OrderDetailDisplayModel
    {
        public int OrDetailId { get; set; }
        public int OrId { get; set; }
        public int PrId { get; set; }
        public string PrName { get; set; } = string.Empty;
        public int OrQuantity { get; set; }
        public decimal OrTotalPrice { get; set; }
        public string OrTotalPriceFormatted => $"{OrTotalPrice:N0} 円";
    }

    /// <summary>
    /// 8. 受注管理サービス
    /// 8.1 受注登録機能
    /// 8.2 受注更新機能
    /// 8.3 受注一覧表示機能
    /// 8.4 受注検索機能
    /// 8.5 受注非表示機能 (フラグ 0 -> 2 更新)
    /// </summary>
    public class OrderService
    {
        // =====================================================================
        // 8.1 受注登録機能
        // =====================================================================
        public (bool Success, string Message, TOrder? Order) RegisterOrder(TOrder order, List<TOrderDetail>? details = null)
        {
            if (order == null)
            {
                return (false, "受注情報が指定されていません。", null);
            }

            if (order.ClId <= 0)
            {
                return (false, "顧客を選択してください。", null);
            }

            if (order.SoId <= 0)
            {
                return (false, "営業所を選択してください。", null);
            }

            if (order.EmId <= 0)
            {
                return (false, "担当社員を選択してください。", null);
            }

            if (order.OrDate == default)
            {
                order.OrDate = DateTime.Today;
            }

            try
            {
                using var context = new SalesManagementContext();

                order.OrFlag = 0;
                order.OrStateFlag = 0;
                order.OrHidden = null;
                order.ClCharge = (order.ClCharge ?? string.Empty).Trim();

                context.TOrders.Add(order);
                context.SaveChanges();

                if (details != null && details.Count > 0)
                {
                    foreach (var d in details)
                    {
                        d.OrId = order.OrId;
                        context.TOrderDetails.Add(d);
                    }
                    context.SaveChanges();
                }

                return (true, $"受注ID: {order.OrId} を正常に登録しました。", order);
            }
            catch (Exception ex)
            {
                return (false, $"受注登録中にエラーが発生しました: {ex.Message}", null);
            }
        }

        // =====================================================================
        // 8.2 受注更新機能
        // =====================================================================
        public (bool Success, string Message) UpdateOrder(int orId, int clId, string? clCharge, int soId, int emId, DateTime orDate, int? stateFlag = null)
        {
            if (orId <= 0)
            {
                return (false, "受注IDが正しく指定されていません。");
            }

            try
            {
                using var context = new SalesManagementContext();
                var target = context.TOrders.FirstOrDefault(o => o.OrId == orId);
                if (target == null)
                {
                    return (false, $"受注ID: {orId} が見つかりませんでした。");
                }

                if (clId > 0) target.ClId = clId;
                if (clCharge != null) target.ClCharge = clCharge.Trim();
                if (soId > 0) target.SoId = soId;
                if (emId > 0) target.EmId = emId;
                if (orDate != default) target.OrDate = orDate;
                if (stateFlag.HasValue) target.OrStateFlag = stateFlag.Value;

                context.SaveChanges();
                return (true, $"受注ID: {orId} の情報を更新しました。");
            }
            catch (Exception ex)
            {
                return (false, $"受注更新中にエラーが発生しました: {ex.Message}");
            }
        }

        // =====================================================================
        // 8.3 受注一覧表示機能
        // =====================================================================
        public List<OrderDisplayModel> GetAllOrders(bool includeHidden = false)
        {
            try
            {
                using var context = new SalesManagementContext();
                var query = context.TOrders
                    .AsNoTracking()
                    .Include(o => o.Cl)
                    .Include(o => o.So)
                    .Include(o => o.Em)
                    .Include(o => o.TOrderDetails)
                    .AsQueryable();

                if (!includeHidden)
                {
                    query = query.Where(o => o.OrFlag != 2);
                }

                return query
                    .OrderByDescending(o => o.OrDate)
                    .ThenByDescending(o => o.OrId)
                    .AsEnumerable()
                    .Select(o => ToDisplayModel(o))
                    .ToList();
            }
            catch (Exception)
            {
                return new List<OrderDisplayModel>();
            }
        }

        // =====================================================================
        // 8.4 受注検索機能
        // =====================================================================
        public List<OrderDisplayModel> SearchOrders(
            int? orId = null,
            string? clName = null,
            int? soId = null,
            string? emName = null,
            DateTime? dateFrom = null,
            DateTime? dateTo = null,
            int? stateFlag = null,
            bool includeHidden = false)
        {
            try
            {
                using var context = new SalesManagementContext();
                var query = context.TOrders
                    .AsNoTracking()
                    .Include(o => o.Cl)
                    .Include(o => o.So)
                    .Include(o => o.Em)
                    .Include(o => o.TOrderDetails)
                    .AsQueryable();

                if (orId.HasValue && orId.Value > 0)
                {
                    query = query.Where(o => o.OrId == orId.Value);
                }

                if (!string.IsNullOrWhiteSpace(clName))
                {
                    string trimmed = clName.Trim();
                    query = query.Where(o => o.Cl.ClName.Contains(trimmed));
                }

                if (soId.HasValue && soId.Value > 0)
                {
                    query = query.Where(o => o.SoId == soId.Value);
                }

                if (!string.IsNullOrWhiteSpace(emName))
                {
                    string trimmed = emName.Trim();
                    query = query.Where(o => o.Em.EmName.Contains(trimmed));
                }

                if (dateFrom.HasValue)
                {
                    query = query.Where(o => o.OrDate >= dateFrom.Value.Date);
                }

                if (dateTo.HasValue)
                {
                    query = query.Where(o => o.OrDate <= dateTo.Value.Date);
                }

                if (stateFlag.HasValue)
                {
                    query = query.Where(o => o.OrStateFlag == stateFlag.Value);
                }

                if (!includeHidden)
                {
                    query = query.Where(o => o.OrFlag != 2);
                }

                return query
                    .OrderByDescending(o => o.OrDate)
                    .ThenByDescending(o => o.OrId)
                    .AsEnumerable()
                    .Select(o => ToDisplayModel(o))
                    .ToList();
            }
            catch (Exception)
            {
                return new List<OrderDisplayModel>();
            }
        }

        // =====================================================================
        // 8.5 受注非表示機能 (フラグ 0 -> 2 更新)
        // =====================================================================
        public (bool Success, string Message) HideOrder(int orId, string reason)
        {
            if (orId <= 0)
            {
                return (false, "対象の受注IDが正しく指定されていません。");
            }

            try
            {
                using var context = new SalesManagementContext();
                var target = context.TOrders.FirstOrDefault(o => o.OrId == orId);
                if (target == null)
                {
                    return (false, $"受注ID: {orId} が見つかりませんでした。");
                }

                target.OrFlag = 2;
                target.OrHidden = string.IsNullOrWhiteSpace(reason) ? "管理者による非表示設定" : reason.Trim();

                context.SaveChanges();
                return (true, $"受注ID: {orId} を非表示に設定しました。");
            }
            catch (Exception ex)
            {
                return (false, $"受注非表示処理中にエラーが発生しました: {ex.Message}");
            }
        }

        // =====================================================================
        // 受注明細取得
        // =====================================================================
        public List<OrderDetailDisplayModel> GetOrderDetails(int orId)
        {
            try
            {
                using var context = new SalesManagementContext();
                return context.TOrderDetails
                    .AsNoTracking()
                    .Include(d => d.Pr)
                    .Where(d => d.OrId == orId)
                    .Select(d => new OrderDetailDisplayModel
                    {
                        OrDetailId = d.OrDetailId,
                        OrId = d.OrId,
                        PrId = d.PrId,
                        PrName = d.Pr != null ? d.Pr.PrName : $"商品ID: {d.PrId}",
                        OrQuantity = d.OrQuantity,
                        OrTotalPrice = d.OrTotalPrice
                    })
                    .ToList();
            }
            catch
            {
                return new List<OrderDetailDisplayModel>();
            }
        }

        // =====================================================================
        // マスタ取得ヘルパー
        // =====================================================================
        public List<MSalesOffice> GetSalesOffices()
        {
            try
            {
                using var context = new SalesManagementContext();
                return context.MSalesOffices
                    .AsNoTracking()
                    .Where(s => s.SoFlag != 2)
                    .OrderBy(s => s.SoId)
                    .ToList();
            }
            catch
            {
                return new List<MSalesOffice>();
            }
        }

        public List<MClient> GetClients()
        {
            try
            {
                using var context = new SalesManagementContext();
                return context.MClients
                    .AsNoTracking()
                    .Where(c => c.ClFlag != 2)
                    .OrderBy(c => c.ClId)
                    .ToList();
            }
            catch
            {
                return new List<MClient>();
            }
        }

        public List<MEmployee> GetEmployees()
        {
            try
            {
                using var context = new SalesManagementContext();
                return context.MEmployees
                    .AsNoTracking()
                    .Where(e => e.EmFlag != 2)
                    .OrderBy(e => e.EmId)
                    .ToList();
            }
            catch
            {
                return new List<MEmployee>();
            }
        }

        public List<MProduct> GetProducts()
        {
            try
            {
                using var context = new SalesManagementContext();
                return context.MProducts
                    .AsNoTracking()
                    .Where(p => p.PrFlag != 2)
                    .OrderBy(p => p.PrId)
                    .ToList();
            }
            catch
            {
                return new List<MProduct>();
            }
        }

        /// <summary>
        /// 8.5 受注確定機能 (フラグ 0 -> 1 更新、T_Chumon / T_ChumonDetail 作成)
        /// </summary>
        public (bool Success, string Message) ConfirmOrder(int orId)
        {
            if (orId <= 0)
            {
                return (false, "対象の受注IDが正しく指定されていません。");
            }

            try
            {
                using var context = new SalesManagementContext();
                using var transaction = context.Database.BeginTransaction();

                var order = context.TOrders
                    .Include(o => o.TOrderDetails)
                    .FirstOrDefault(o => o.OrId == orId);

                if (order == null)
                {
                    return (false, $"受注ID: {orId} が見つかりませんでした。");
                }

                if (order.OrFlag != 0)
                {
                    return (false, "非表示の受注は確定できません。");
                }

                if ((order.OrStateFlag ?? 0) == 1)
                {
                    return (false, $"受注ID: {orId} はすでに確定済みです。");
                }

                if (order.TOrderDetails == null || order.TOrderDetails.Count == 0)
                {
                    return (false, "受注明細が登録されていないため確定できません。");
                }

                if (context.TChumons.Any(c => c.OrId == order.OrId && c.ChFlag != 2))
                {
                    return (false, $"受注ID: {orId} の注文データはすでに作成されています。");
                }

                // 設計書 p.19 ②-1, ②-2: T_Chumon / T_ChumonDetail 作成
                var chumon = new TChumon
                {
                    SoId = order.SoId,
                    ClId = order.ClId,
                    OrId = order.OrId,
                    ChDate = DateTime.Today,
                    ChStateFlag = 0,
                    EmId = null,
                    ChFlag = 0,
                    ChHidden = null
                };

                foreach (var detail in order.TOrderDetails)
                {
                    chumon.TChumonDetails.Add(new TChumonDetail
                    {
                        PrId = detail.PrId,
                        ChQuantity = detail.OrQuantity
                    });
                }

                context.TChumons.Add(chumon);

                // 設計書 p.19 ②-3: OrStateFlag を 0 -> 1 に変更
                order.OrStateFlag = 1;

                context.SaveChanges();
                transaction.Commit();

                return (true, $"受注ID: {orId} を確定し、注文管理（注文ID: {chumon.ChId}）へ送信しました。");
            }
            catch (Exception ex)
            {
                return (false, $"受注確定処理中にエラーが発生しました: {ex.InnerException?.Message ?? ex.Message}");
            }
        }

        /// <summary>
        /// 受注完全削除機能
        /// </summary>
        public (bool Success, string Message) DeleteOrder(int orId)
        {
            if (orId <= 0)
            {
                return (false, "削除対象の受注IDが正しくありません。");
            }

            try
            {
                using var context = new SalesManagementContext();
                var order = context.TOrders
                    .Include(o => o.TOrderDetails)
                    .FirstOrDefault(o => o.OrId == orId);

                if (order == null)
                {
                    return (false, $"受注ID: {orId} のデータが見つかりません。");
                }

                // 関連データ（出庫・注文・入荷・出荷・売上）が存在するか確認
                bool hasRelated = context.TSyukkos.Any(x => x.OrId == orId) ||
                                  context.TChumons.Any(x => x.OrId == orId) ||
                                  context.TArrivals.Any(x => x.OrId == orId) ||
                                  context.TShipments.Any(x => x.OrId == orId) ||
                                  context.TSales.Any(x => x.OrId == orId);
                if (hasRelated)
                {
                    return (false,
                        "この受注には関連する後続業務データ（注文・出庫・入荷・出荷・売上など）が存在するため、完全削除できません。\n非表示機能を使用してください。");
                }

                if (order.TOrderDetails != null && order.TOrderDetails.Any())
                {
                    context.TOrderDetails.RemoveRange(order.TOrderDetails);
                }

                context.TOrders.Remove(order);
                context.SaveChanges();

                return (true, $"受注ID: {orId} の受注データを完全に削除しました。");
            }
            catch (Exception ex)
            {
                return (false, $"受注削除中にエラーが発生しました: {ex.Message}");
            }
        }

        private OrderDisplayModel ToDisplayModel(TOrder o)
        {
            decimal total = o.TOrderDetails?.Sum(d => d.OrTotalPrice) ?? 0m;
            int count = o.TOrderDetails?.Count ?? 0;

            return new OrderDisplayModel
            {
                OrId = o.OrId,
                ClId = o.ClId,
                ClName = StringSanitizer.FixMojibake(o.Cl?.ClName) ?? $"顧客 #{o.ClId}",
                ClCharge = StringSanitizer.FixMojibake(o.ClCharge),
                SoId = o.SoId,
                SoName = o.So?.SoName ?? $"営業所 #{o.SoId}",
                EmId = o.EmId,
                EmName = StringSanitizer.FixMojibake(o.Em?.EmName) ?? $"社員 #{o.EmId}",
                OrDate = o.OrDate,
                TotalAmount = total,
                DetailCount = count,
                OrStateFlag = o.OrStateFlag,
                OrFlag = o.OrFlag,
                OrHidden = o.OrHidden
            };
        }
    }
}
