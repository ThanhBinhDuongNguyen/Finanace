"use client";

import { ReportFrame } from "../../../components/ui/ReportFrame";
import { MetricCard } from "../../../components/ui/MetricCard";

import { type ReactElement, useMemo, useState } from "react";
import { Bar, BarChart, CartesianGrid, ComposedChart, Legend, Line, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";

type MetricKind = "money" | "percent" | "count" | "ratio";
type MetricRow = { label: string; kind: MetricKind; metric: keyof ReturnType<typeof summarize> };
type GroupRow = { label: string; type: "group" };
type TableRow = MetricRow | GroupRow;

const months = ["01/2026", "02/2026", "03/2026", "04/2026", "05/2026", "06/2026", "07/2026", "08/2026", "09/2026", "10/2026", "11/2026", "12/2026"];
const stores = [
  { id: "ch01", label: "CH01 – Q1 – Nguyễn Trãi", factor: 1, itemsPerBillShift: 0 },
  { id: "ch02", label: "CH02 – Q7 – Crescent Mall", factor: 0.77, itemsPerBillShift: 0.022 },
  { id: "ch03", label: "CH03 – Thủ Đức – Vincom", factor: 0.78, itemsPerBillShift: 0.006 },
  { id: "ch04", label: "CH04 – Hà Nội – Phố Huế", factor: 0.64, itemsPerBillShift: 0.028 },
  { id: "ch05", label: "CH05 – Đà Nẵng – Lê Duẩn", factor: 0.34, itemsPerBillShift: -0.045 },
] as const;
type StoreId = "all" | (typeof stores)[number]["id"];
const demoStoreAreaM2 = 180;

const baseRevenue = [2632.6, 2047.3, 2344.1, 2331.9, 2300.8, 2208.6, 2533.8, 2392.3, 2478.2, 2544.3, 2917.3, 3498];
const baseCogs = [1418, 1088.5, 1238, 1263, 1251.9, 1177.7, 1349.2, 1282.2, 1343.2, 1354.3, 1561, 1853];
const baseOperating = [499.1, 474, 499, 491.8, 482.6, 485.4, 504.6, 496.4, 495.6, 497.6, 521, 548.1];
const baseFootfall = [20482, 15428, 18513, 17804, 16339, 16227, 18920, 16587, 20561, 19927, 21352, 30559];
const baseBills = [4415, 3182, 3256, 3750, 3558, 3439, 3693, 3538, 3818, 3976, 4463, 5238];
const baseProducts = [1.54, 1.6, 1.64, 1.67, 1.69, 1.53, 1.64, 1.69, 1.69, 1.71, 1.78, 1.67];

function demoStoreMonth(store: (typeof stores)[number], index: number) {
  const bills = Math.round(baseBills[index] * store.factor);
  return {
    revenue: baseRevenue[index] * store.factor,
    cogs: baseCogs[index] * store.factor,
    operating: baseOperating[index] * store.factor,
    depreciation: 45 * store.factor,
    footfall: Math.round(baseFootfall[index] * store.factor),
    bills,
    items: Math.round(bills * (baseProducts[index] + store.itemsPerBillShift)),
    areaM2: demoStoreAreaM2,
  };
}

function summarize(entries: ReturnType<typeof demoStoreMonth>[]) {
  const sums = entries.reduce((total, entry) => ({
    revenue: total.revenue + entry.revenue,
    cogs: total.cogs + entry.cogs,
    operating: total.operating + entry.operating,
    depreciation: total.depreciation + entry.depreciation,
    footfall: total.footfall + entry.footfall,
    bills: total.bills + entry.bills,
    items: total.items + entry.items,
    areaM2: total.areaM2 + entry.areaM2,
  }), { revenue: 0, cogs: 0, operating: 0, depreciation: 0, footfall: 0, bills: 0, items: 0, areaM2: 0 });
  const { revenue, cogs, operating, depreciation, footfall, bills, items, areaM2 } = sums;
  const grossProfit = revenue - cogs;
  const ebitda = grossProfit - operating;
  const profit = ebitda - depreciation;

  return {
    revenue,
    cogs,
    grossProfit,
    grossMargin: grossProfit / revenue * 100,
    operating,
    ebitda,
    depreciation,
    profit,
    profitMargin: profit / revenue * 100,
    footfall,
    bills,
    conversion: bills / footfall * 100,
    averageBill: revenue * 1000 / bills,
    products: items / bills,
    revenuePerVisit: revenue * 1000 / footfall,
    revenuePerM2: revenue / areaM2,
  };
}

function format(value: number, kind: MetricKind) {
  if (kind === "percent") return `${value.toFixed(1).replace(".", ",")}%`;
  if (kind === "ratio") return value.toFixed(2).replace(".", ",");
  const rounded = kind === "count" ? Math.round(value) : value;
  return new Intl.NumberFormat("vi-VN", { maximumFractionDigits: kind === "count" ? 0 : 1 }).format(rounded);
}

function growth(from: number, to: number) {
  const value = ((to - from) / from) * 100;
  return `${value >= 0 ? "+" : ""}${value.toFixed(1).replace(".", ",")}%`;
}

export function StoreTrackingReport() {
  const [storeId, setStoreId] = useState<StoreId>("ch01");
  const [fromIndex, setFromIndex] = useState(0);
  const [toIndex, setToIndex] = useState(11);
  const monthlyEntries = useMemo(() => {
    const selectedStores = storeId === "all" ? stores : stores.filter((store) => store.id === storeId);
    return months.map((_, index) => selectedStores.map((store) => demoStoreMonth(store, index)));
  }, [storeId]);
  const selectedEntries = monthlyEntries.slice(fromIndex, toIndex + 1);
  const monthly = selectedEntries.map((entries, index) => ({
    month: months[fromIndex + index],
    ...summarize(entries),
  }));
  const period = summarize(selectedEntries.flat());

  const rows: TableRow[] = [
    { type: "group", label: "LÃI LỖ" },
    { label: "Doanh thu thuần", kind: "money", metric: "revenue" },
    { label: "Giá vốn", kind: "money", metric: "cogs" },
    { label: "Lãi gộp", kind: "money", metric: "grossProfit" },
    { label: "Biên lãi gộp", kind: "percent", metric: "grossMargin" },
    { label: "Chi phí vận hành", kind: "money", metric: "operating" },
    { label: "EBITDA cửa hàng", kind: "money", metric: "ebitda" },
    { label: "Khấu hao", kind: "money", metric: "depreciation" },
    { label: "LỢI NHUẬN CỬA HÀNG", kind: "money", metric: "profit" },
    { label: "Biên lợi nhuận", kind: "percent", metric: "profitMargin" },
    { type: "group", label: "KHÁCH & BÁN HÀNG" },
    { label: "Footfall", kind: "count", metric: "footfall" },
    { label: "Số bill", kind: "count", metric: "bills" },
    { label: "Tỷ lệ chuyển đổi", kind: "percent", metric: "conversion" },
    { label: "Giá trị bill TB (nghìn đ)", kind: "money", metric: "averageBill" },
    { label: "SP / bill", kind: "ratio", metric: "products" },
    { label: "Doanh thu / lượt khách (nghìn đ)", kind: "money", metric: "revenuePerVisit" },
    { label: "Doanh thu / m²/tháng (tr.đ)", kind: "money", metric: "revenuePerM2" },
  ];
  const rangeLabel = `${months[fromIndex]} → ${months[toIndex]}`;
  const kpis = [
    { label: "Doanh thu", metric: "revenue" },
    { label: "LN cửa hàng", metric: "profit" },
    { label: "Footfall", metric: "footfall" },
    { label: "Chuyển đổi", metric: "conversion" },
    { label: "Bill TB", metric: "averageBill" },
  ] as const;
  const firstMonth = monthly[0];
  const lastMonth = monthly[monthly.length - 1];

  return <div className="space-y-5"><section className="finance-filter-bar"><label className="flex items-center gap-2">Cửa hàng:<select value={storeId} onChange={(event) => setStoreId(event.target.value as typeof storeId)} className="rounded border border-slate-300 px-2 py-1"><option value="all">Toàn chuỗi</option>{stores.map((item) => <option key={item.id} value={item.id}>{item.label}</option>)}</select></label><label className="flex items-center gap-2">Từ tháng:<select value={fromIndex} onChange={(event) => setFromIndex(Math.min(Number(event.target.value), toIndex))} className="rounded border border-slate-300 px-2 py-1">{months.map((month, index) => <option key={month} value={index}>{month}</option>)}</select></label><label className="flex items-center gap-2">Đến tháng:<select value={toIndex} onChange={(event) => setToIndex(Math.max(Number(event.target.value), fromIndex))} className="rounded border border-slate-300 px-2 py-1">{months.map((month, index) => <option key={month} value={index}>{month}</option>)}</select></label><span className="text-sm text-slate-500">Đơn vị: triệu đồng</span></section><div><p className="mb-3 text-sm text-slate-500">Biến động trong kỳ {rangeLabel}</p><div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-5">{kpis.map((kpi) => <MetricCard key={kpi.label} label={kpi.label} value={growth(firstMonth[kpi.metric], lastMonth[kpi.metric])} tone={lastMonth[kpi.metric] >= firstMonth[kpi.metric] ? "positive" : "warning"} />)}</div></div><ReportFrame title="Lãi lỗ và hiệu quả theo tháng" description="Đơn vị tài chính: triệu đồng; tỷ lệ và số lượng theo tiêu đề cột." scrollHint><div className="finance-table-scroll" tabIndex={0} role="region" aria-label="Bảng hiệu quả cửa hàng có thể cuộn ngang"><table className="finance-table min-w-[1240px]"><caption className="sr-only">Lãi lỗ và hiệu quả cửa hàng theo tháng</caption><thead className="bg-[var(--brand)] text-white"><tr><th scope="col" className="sticky left-0 z-10 min-w-[var(--report-label-width)] bg-[var(--brand)] px-2 py-1.5 text-center">Chỉ tiêu</th>{monthly.map(({ month }) => <th scope="col" key={month} className="min-w-20 px-2 py-1.5">{month}</th>)}<th scope="col" className="min-w-24 px-2 py-1.5">Cả kỳ</th></tr></thead><tbody>{rows.map((row) => "type" in row ? <tr key={row.label} className="finance-row-group bg-[var(--brand-soft)] font-bold text-[var(--brand)]"><td className="sticky left-0 z-10 min-w-[var(--report-label-width)] bg-[var(--brand-soft)] px-2 py-1 text-left">{row.label}</td><td colSpan={monthly.length + 1} className="bg-[var(--brand-soft)]" /></tr> : <tr key={row.label} className={`border-b border-slate-200 ${row.label === "LỢI NHUẬN CỬA HÀNG" || row.label === "Lãi gộp" || row.label === "EBITDA cửa hàng" || row.label === "Doanh thu thuần" || row.label === "Footfall" || row.label === "Tỷ lệ chuyển đổi" || row.label === "Giá trị bill TB (nghìn đ)" ? "font-bold" : ""} ${row.kind === "percent" ? "italic text-slate-600" : ""}`}><td className="sticky left-0 z-10 bg-white px-2 py-1 text-left whitespace-nowrap">{row.label}</td>{monthly.map((month) => <td key={month.month} className="px-2 py-1 whitespace-nowrap">{format(month[row.metric], row.kind)}</td>)}<td className="px-2 py-1 font-semibold whitespace-nowrap">{format(period[row.metric], row.kind)}</td></tr>)}</tbody></table></div></ReportFrame><div className="grid gap-5 2xl:grid-cols-3"><ChartCard title="Doanh thu & biên lợi nhuận"><ComposedChart data={monthly}><CartesianGrid stroke="var(--line)" vertical={false} /><XAxis dataKey="month" angle={-45} textAnchor="end" height={55} tick={{ fontSize: 12 }} /><YAxis yAxisId="left" /><YAxis yAxisId="right" orientation="right" unit="%" /><Tooltip /><Legend verticalAlign="top" height={30} /><Bar isAnimationActive={false} yAxisId="left" dataKey="revenue" name="Doanh thu" fill="var(--brand)" /><Line isAnimationActive={false} yAxisId="right" dataKey="grossMargin" name="Biên LN %" stroke="var(--chart-3)" strokeWidth={3} /></ComposedChart></ChartCard><ChartCard title="Lợi nhuận cửa hàng"><BarChart data={monthly}><CartesianGrid stroke="var(--line)" vertical={false} /><XAxis dataKey="month" angle={-45} textAnchor="end" height={55} tick={{ fontSize: 12 }} /><YAxis /><Tooltip /><Bar isAnimationActive={false} dataKey="profit" name="Lợi nhuận" fill="var(--chart-2)" /></BarChart></ChartCard><ChartCard title="Footfall & tỷ lệ chuyển đổi"><ComposedChart data={monthly}><CartesianGrid stroke="var(--line)" vertical={false} /><XAxis dataKey="month" angle={-45} textAnchor="end" height={55} tick={{ fontSize: 12 }} /><YAxis yAxisId="left" /><YAxis yAxisId="right" orientation="right" unit="%" /><Tooltip /><Legend verticalAlign="top" height={30} /><Bar isAnimationActive={false} yAxisId="left" dataKey="footfall" name="Footfall" fill="var(--brand)" /><Line isAnimationActive={false} yAxisId="right" dataKey="conversion" name="Chuyển đổi %" stroke="var(--chart-3)" strokeWidth={3} /></ComposedChart></ChartCard><ChartCard title="Giá trị bill TB & SP/bill"><ComposedChart data={monthly}><CartesianGrid stroke="var(--line)" vertical={false} /><XAxis dataKey="month" angle={-45} textAnchor="end" height={55} tick={{ fontSize: 12 }} /><YAxis yAxisId="left" /><YAxis yAxisId="right" orientation="right" /><Tooltip /><Legend verticalAlign="top" height={30} /><Bar isAnimationActive={false} yAxisId="left" dataKey="averageBill" name="Bill TB (nghìn đ)" fill="var(--brand)" /><Line isAnimationActive={false} yAxisId="right" dataKey="products" name="SP/bill" stroke="var(--chart-3)" strokeWidth={3} /></ComposedChart></ChartCard></div></div>;
}

function ChartCard({ title, children }: { title: string; children: ReactElement }) {
  return <ReportFrame title={title}><div className="finance-chart"><ResponsiveContainer width="100%" height="100%">{children}</ResponsiveContainer></div></ReportFrame>;
}
