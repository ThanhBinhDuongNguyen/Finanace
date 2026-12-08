namespace Finance.Application.Planning;

public sealed record CashEntry(DateOnly Date, string Direction, decimal Amount, string Description);
public sealed record CashPlan(DateOnly WeekStart, decimal OpeningBalance, decimal MinimumBalance, CashEntry[] Entries);
public sealed record CashWeek(DateOnly Start, DateOnly End, decimal OpeningBalance, decimal Inflow, decimal Outflow,
    decimal ClosingBalance, bool BelowMinimum);
public sealed record DailyInput(DateOnly Date, int Orders, int Units, decimal Revenue, decimal PaymentFees,
    decimal AdSpend, decimal Cogs, decimal Refunds, decimal OperatingCost);
public sealed record DailyPlan(DateOnly Month, DailyInput[] Rows);
public sealed record ProfitTotals(int Orders, int Units, decimal Revenue, decimal NetAfterFees, decimal AdSpend,
    decimal Cogs, decimal Refunds, decimal OperatingCost, decimal? Aov, decimal? Cpa, decimal? Roas, decimal Profit, decimal? MarginPercent);
public sealed record ProfitDay(DateOnly Date, ProfitTotals? Totals);
public sealed record DailyReport(ProfitDay[] Days, ProfitTotals? Total);

public static class CommercialPlanning
{
    public static string Currency(string value)
    {
        var code = value?.Trim().ToUpperInvariant();
        return code is "VND" or "USD" ? code : throw new ArgumentException("Kế hoạch hỗ trợ VND hoặc USD.");
    }

    public static DateOnly Month(DateOnly value)
    {
        if (value.Year is < 2000 or > 2099 || value.Day != 1)
            throw new ArgumentException("Kỳ phải là ngày đầu tháng, trong khoảng 2000–2099.");
        return value;
    }

    public static CashWeek[] Project(CashPlan plan, string currency)
    {
        if (plan.WeekStart.Year is < 2000 or > 2099 || plan.WeekStart.DayOfWeek != DayOfWeek.Monday)
            throw new ArgumentException("Ngày bắt đầu phải là thứ Hai, trong khoảng 2000–2099.");
        RequireMoney(plan.OpeningBalance, currency, allowNegative: true);
        RequireMoney(plan.MinimumBalance, currency);
        if (plan.Entries is null || plan.Entries.Length > 1000)
            throw new ArgumentException("Kế hoạch hỗ trợ tối đa 1.000 khoản thu chi.");
        foreach (var entry in plan.Entries)
        {
            if (entry is null || entry.Date.Year is < 2000 or > 2100 || entry.Direction is not ("In" or "Out") ||
                entry.Amount <= 0 || string.IsNullOrWhiteSpace(entry.Description) || entry.Description.Length > 200)
                throw new ArgumentException("Mỗi khoản cần ngày, chiều thu/chi, số tiền dương và diễn giải tối đa 200 ký tự.");
            RequireMoney(entry.Amount, currency);
        }

        var weeks = new CashWeek[13];
        var balance = plan.OpeningBalance;
        for (var index = 0; index < weeks.Length; index++)
        {
            var start = plan.WeekStart.AddDays(index * 7);
            var end = start.AddDays(6);
            var entries = plan.Entries.Where(item => item.Date >= start && item.Date <= end).ToArray();
            var inflow = entries.Where(item => item.Direction == "In").Sum(item => item.Amount);
            var outflow = entries.Where(item => item.Direction == "Out").Sum(item => item.Amount);
            var closing = balance + inflow - outflow;
            weeks[index] = new(start, end, balance, inflow, outflow, closing, closing < plan.MinimumBalance);
            balance = closing;
        }
        return weeks;
    }

    public static DailyReport Report(DailyPlan plan, string currency)
    {
        var month = Month(plan.Month);
        var days = DateTime.DaysInMonth(month.Year, month.Month);
        if (plan.Rows is null || plan.Rows.Length > days)
            throw new ArgumentException("Mỗi ngày trong kỳ có tối đa một dòng lãi lỗ.");
        var rows = new Dictionary<DateOnly, DailyInput>();
        foreach (var row in plan.Rows)
        {
            if (row is null || row.Date < month || row.Date >= month.AddMonths(1) ||
                row.Orders is < 0 or > 1_000_000 || row.Units is < 0 or > 10_000_000 ||
                !rows.TryAdd(row.Date, row))
                throw new ArgumentException("Ngày bị trùng, ngoài kỳ hoặc số đơn/sản phẩm không hợp lệ.");
            foreach (var value in new[] { row.Revenue, row.PaymentFees, row.AdSpend, row.Cogs, row.Refunds, row.OperatingCost })
                RequireMoney(value, currency);
        }
        var daily = Enumerable.Range(0, days).Select(month.AddDays).Select(date =>
            new ProfitDay(date, rows.TryGetValue(date, out var row) ? Totals([row]) : null)).ToArray();
        return new(daily, rows.Count > 0 ? Totals(rows.Values) : null);
    }

    private static ProfitTotals Totals(IEnumerable<DailyInput> source)
    {
        var rows = source.ToArray();
        var orders = rows.Sum(row => row.Orders);
        var units = rows.Sum(row => row.Units);
        var revenue = rows.Sum(row => row.Revenue);
        var net = revenue - rows.Sum(row => row.PaymentFees);
        var ads = rows.Sum(row => row.AdSpend);
        var cogs = rows.Sum(row => row.Cogs);
        var refunds = rows.Sum(row => row.Refunds);
        var operating = rows.Sum(row => row.OperatingCost);
        var profit = net - ads - cogs - refunds - operating;
        return new(orders, units, revenue, net, ads, cogs, refunds, operating, Ratio(revenue, orders),
            Ratio(ads, orders), Ratio(revenue, ads), profit, Ratio(profit * 100, revenue));
    }

    private static decimal? Ratio(decimal numerator, decimal denominator) =>
        denominator == 0 ? null : decimal.Round(numerator / denominator, 2, MidpointRounding.AwayFromZero);

    private static void RequireMoney(decimal value, string currency, bool allowNegative = false)
    {
        var places = currency == "VND" ? 0 : 2;
        if ((!allowNegative && value < 0) || Math.Abs(value) > 1_000_000_000_000m || decimal.Round(value, places) != value)
            throw new ArgumentException("Số tiền ngoài giới hạn hoặc sai độ chính xác của đồng tiền.");
    }
}
