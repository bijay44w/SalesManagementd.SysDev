namespace SalesManagement_SysDev
{
    public enum SystemRole
    {
        Admin,
        Sales,
        Logistics
    }

    /// <summary>
    /// 1.4 ログイン判定機能 &amp; システム利用者別アクセス制御 (設計書 p.12, p.109-110)
    /// </summary>
    public static class RoleHelper
    {
        public static SystemRole GetUserRole(MEmployee? employee)
        {
            if (employee == null)
            {
                return SystemRole.Admin;
            }

            string poName = employee.Po?.PoName ?? string.Empty;
            if (poName.Contains("管理") || employee.PoId == 1)
            {
                return SystemRole.Admin;
            }

            if (poName.Contains("営業") || employee.PoId == 2)
            {
                return SystemRole.Sales;
            }

            if (poName.Contains("物流") || employee.PoId == 3)
            {
                return SystemRole.Logistics;
            }

            return SystemRole.Sales;
        }

        public static bool CanAccessModule(MEmployee? employee, string tag)
        {
            if (string.IsNullOrEmpty(tag) || tag == "00" || tag == "AI" || tag == "EXIT" || tag == "PROFILE")
            {
                return true;
            }

            return GetUserRole(employee) switch
            {
                SystemRole.Admin => tag is "03" or "04" or "05" or "06" or "07" or "08" or "09" or "10" or "11" or "12" or "13" or "14",
                SystemRole.Sales => tag is "03" or "07" or "08" or "09" or "13" or "14",
                SystemRole.Logistics => tag is "04" or "05" or "10" or "11" or "12",
                _ => false
            };
        }
    }
}
