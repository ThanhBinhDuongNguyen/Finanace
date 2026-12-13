"use client";

import Link from "next/link";
import { Bar, BarChart, CartesianGrid, ResponsiveContainer, Tooltip, XAxis, YAxis, Legend } from "recharts";
import { useState } from "react";
import { useMutation, useQuery } from "@tanstack/react-query";
import { authService } from "../../../services/finance/auth.service";
import { reportService, type JournalAmounts, type ManagementReport as Report } from "../../../services/finance/report.service";
import { apiError } from "../../../services/http";
import { ReportFrame } from "../../../components/ui/ReportFrame";

type View = "overview" | "profit" | "cash" | "trial" | "quality";
const names: Record<View, string> = { overview: "Tổng quan từ journal", profit: "Lãi lỗ quản trị từ journal", cash: "Dòng tiền theo journal và đối soát", trial: "Cân đối phát sinh tài khoản", quality: "Độ phủ và kiểm tra số liệu nguồn" };
const fmt = new Intl.NumberFormat("vi-VN", { maximumFractionDigits: 2 });
const num = (value: number | null | undefined) => value == null ? "—" : fmt.format(value);
const metricRows: Array<[string, keyof JournalAmounts, boolean?]> = [
  ["Doanh thu ghi sổ (511)", "grossRevenue"], ["Giảm trừ (521)", "deductions"], ["Doanh thu thuần", "netRevenue"], ["Giá vốn (632)", "cogs"],
  ["Lãi gộp theo sổ", "grossProfit"], ["Biên lãi gộp", "grossMarginPercent", true], ["Chi phí bán hàng (641)", "sellingExpense"], ["Chi phí quản lý (642)", "adminExpense"], ["Lợi nhuận quản trị theo sổ", "managementProfit"], ["Biên lợi nhuận quản trị", "managementMarginPercent", true],
];

export function ManagementReport({ view }: { view: View }) {
  const session = useQuery({ queryKey: ["session"], queryFn: authService.me, retry: false });
  const [shop, setShop] = useState(""), [year, setYear] = useState("2026"), [currency, setCurrency] = useState("VND");
  const shopCode = shop || session.data?.shops[0] || "";
  const params = { shopCode, year: Number(year), currency };
  const enabled = !!shopCode && /^\d{4}$/.test(year) && params.year >= 1900 && params.year <= 9998 && /^[A-Z]{3}$/.test(currency);
  const report = useQuery({ queryKey: ["finance", "management", shopCode, currency, year], queryFn: () => reportService.management(params), enabled, retry: false });
  const download = useMutation({ mutationFn: () => reportService.exportManagement(params), onSuccess: blob => {
    const url = URL.createObjectURL(blob), link = document.createElement("a"); link.href = url; link.download = `finance-${shopCode}-${currency}-${year}.csv`; link.click(); setTimeout(() => URL.revokeObjectURL(url), 1000);
  } });
  const data = report.data;
  return <div className="space-y-5">
    <section className="finance-panel" aria-label="Bộ lọc báo cáo từ sổ"><div className="grid gap-3 sm:grid-cols-3">
      <label className="text-sm">Shop báo cáo<select className="finance-control mt-1" value={shopCode} disabled={download.isPending} onChange={event => setShop(event.target.value)}>{session.data?.shops.map(id => <option key={id}>{id}</option>)}</select></label>
      <label className="text-sm">Năm báo cáo<input type="number" min="1900" max="9998" placeholder="Ví dụ: 2026" className="finance-control mt-1" value={year} disabled={download.isPending} onChange={event => setYear(event.target.value)} /></label>
      <label className="text-sm">Tiền tệ báo cáo<input maxLength={3} className="finance-control mt-1" value={currency} disabled={download.isPending} onChange={event => setCurrency(event.target.value.toUpperCase())} /></label>
    </div><div className="mt-4 flex flex-wrap gap-3"><button className="finance-button" disabled={!data || report.isFetching || download.isPending} onClick={() => download.mutate()}>{download.isPending ? "Đang xuất…" : "Xuất số liệu nguồn CSV"}</button><button className="finance-button-secondary" disabled={!enabled || report.isFetching} onClick={() => void report.refetch()}>Tải lại báo cáo</button></div>{download.isError && <p role="alert" className="mt-3 text-sm text-red-700">{apiError(download.error)}</p>}</section>
    {!enabled ? <p role="status" className="finance-panel text-sm">Chọn năm hợp lệ và mã tiền tệ gồm 3 chữ cái để tải báo cáo.</p> : report.isPending ? <p role="status" className="finance-panel">Đang tổng hợp bút toán…</p> : report.isError ? <p role="alert" className="finance-alert" data-tone="danger">{apiError(report.error)}</p> : data && <>
      <section className="finance-panel space-y-3 text-sm"><p><strong>Nguồn API:</strong> {data.shopCode} · {data.year} · {data.currency} · {data.months.filter(month => month.journalCount > 0).length}/12 tháng có journal.</p><p className="text-slate-500">Snapshot {new Date(data.snapshotAt).toLocaleString("vi-VN", { timeZone: "Asia/Ho_Chi_Minh" })} · {data.definitionVersion} · Ngày nguồn: {data.timezone} · Dòng chưa xác định: {data.unknownCount}</p><p className="rounded bg-amber-50 p-3 text-amber-900">{data.sourceStatus === "Missing" ? "Chưa có journal cho kỳ này. Không thay dữ liệu thiếu bằng số minh họa hoặc số 0." : "Số liệu phản ánh bút toán đã ghi nhận; độ đầy đủ chứng từ và phân loại cần được đối chiếu. Đây là báo cáo quản trị theo sổ."}</p>{view === "profit" && <p className="text-slate-500">Dùng cùng định nghĩa với báo cáo sổ: 511, 521, 632, 641, 642. Thuế, EBITDA và các cấu phần ngoài phạm vi này chưa được tính.</p>}{view === "cash" && <p className="text-slate-500">Tiền theo journal 111/112 tách riêng tiền ngân hàng đã ghép đầy đủ; không cộng hai nguồn vào cùng tổng. Chuyển nội bộ 111/112 không tạo thu/chi bên ngoài.</p>}{view === "trial" && <p className="text-slate-500">Số dư đầu kỳ được chuyển từ {data.priorJournalCount} journal trước năm báo cáo. {data.priorJournalCount === 0 ? "Chưa có lịch sử trước kỳ; số dư hiển thị bằng 0 theo sổ local, chưa xác nhận số dư thực tế." : "Độ đầy đủ số dư phụ thuộc lịch sử đã ghi nhận."} Đây là bảng cân đối tài khoản quản trị theo sổ.</p>}{view === "quality" && <p className="text-slate-500">Chưa đủ số dư và mapping để tính các tỷ số thanh khoản/đòn bẩy. Không suy ra sức khỏe tài chính từ số minh họa.</p>}</section>
      {view === "overview" && <><div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">{[["Doanh thu thuần", data.totals?.netRevenue], ["Giá vốn", data.totals?.cogs], ["Lợi nhuận quản trị", data.totals?.managementProfit], ["Dòng tiền theo journal", data.totals?.cashNet]].map(([label, value]) => <div className="finance-panel" key={String(label)}><p className="text-sm text-slate-500">{label}</p><p className="mt-2 text-xl font-semibold">{num(typeof value === "number" ? value : null)} {data.currency}</p></div>)}</div><ReportFrame title="Doanh thu và lợi nhuận quản trị theo tháng" sourceLabel="Journal API" description={`Đơn vị ${data.currency}; không dùng số minh họa, không suy lợi nhuận sau thuế.`}><div className="h-72 min-w-0 overflow-clip"><ResponsiveContainer width="100%" height="100%"><BarChart data={data.months.map(month => ({ month: month.month, revenue: month.amounts?.netRevenue ?? null, profit: month.amounts?.managementProfit ?? null }))}><CartesianGrid vertical={false}/><XAxis dataKey="month"/><YAxis/><Tooltip/><Legend/><Bar dataKey="revenue" name="Doanh thu thuần" fill="var(--brand)" isAnimationActive={false}/><Bar dataKey="profit" name="LN quản trị" fill="var(--chart-2)" isAnimationActive={false}/></BarChart></ResponsiveContainer></div></ReportFrame></>}
      <ReportFrame title={names[view]} description={`Đơn vị: ${data.currency}, giữ nguyên đơn vị nguồn. Dấu — là chưa có dữ liệu/không xác định.`} sourceLabel="Sổ API" scrollHint>
        <div className="finance-table-scroll" role="region" tabIndex={0} aria-label={names[view]}>{view === "profit" ? <ProfitTable data={data} /> : view === "trial" ? <TrialTable data={data} /> : <MonthlyTable data={data} quality={view === "quality"} />}</div>
        <div className="mt-4 flex flex-wrap gap-3 text-sm">{data.months.filter(month => month.journalCount > 0).map(month => <Link className="text-[var(--brand)] underline" key={month.month} href={`/van-hanh-finance?${new URLSearchParams({ section: "report", shop: data.shopCode, currency: data.currency, period: `${data.year}-${String(month.month).padStart(2, "0")}` })}`}>Xem journal tháng {month.month}</Link>)}</div>
      </ReportFrame>
    </>}
  </div>;
}
function ProfitTable({ data }: { data: Report }) {
  return <table className="finance-table min-w-[1100px]"><thead><tr><th scope="col">Chỉ tiêu</th>{data.months.map(month => <th key={month.month} scope="col">Tháng {month.month}</th>)}<th scope="col">Tổng kỳ có journal</th></tr></thead><tbody>{metricRows.map(([label, key, percent]) => <tr key={key}><th scope="row">{label}</th>{[...data.months.map(month => month.amounts), data.totals].map((amounts, i) => { const value = amounts?.[key]; return <td key={i}>{typeof value === "number" ? `${num(value)}${percent ? "%" : ""}` : "—"}</td>; })}</tr>)}</tbody></table>;
}
function MonthlyTable({ data, quality }: { data: Report; quality: boolean }) {
  return <table className="finance-table min-w-[760px]"><thead><tr>{["Tháng", "Journal", "Chưa phân loại", ...(quality ? ["Tổng Nợ", "Tổng Có", "Kiểm tra phát sinh"] : ["Thu theo journal", "Chi theo journal", "Thuần theo journal", "Ngân hàng ghép đủ"])].map(label => <th key={label} scope="col">{label}</th>)}</tr></thead><tbody>{data.months.map(month => {
    const debit = month.amounts?.totalDebit, credit = month.amounts?.totalCredit;
    return <tr key={month.month}><th scope="row">{month.month}/{data.year}</th><td>{month.journalCount}</td><td>{month.unknownCount}</td>{quality ? <><td>{num(debit)}</td><td>{num(credit)}</td><td>{debit == null || credit == null ? "Chưa có journal" : month.amounts?.isBalanced ? "Nợ = Có" : "Cần kiểm tra"}</td></> : <><td>{num(month.amounts?.cashIn)}</td><td>{num(month.amounts?.cashOut)}</td><td>{num(month.amounts?.cashNet)}</td><td>{num(month.matchedBankReceived)}</td></>}</tr>;
  })}</tbody></table>;
}
function TrialTable({ data }: { data: Report }) {
  const keys = ["openingDebit", "openingCredit", "debit", "credit", "closingDebit", "closingCredit"] as const;
  return <table className="finance-table min-w-[800px]"><thead><tr>{["Tài khoản", "Dư đầu Nợ", "Dư đầu Có", "Phát sinh Nợ", "Phát sinh Có", "Dư cuối Nợ", "Dư cuối Có"].map(label => <th scope="col" key={label}>{label}</th>)}</tr></thead><tbody>{data.trialAccounts.map(account => <tr key={account.accountCode}><th scope="row">{account.accountCode}</th>{keys.map(key => <td key={key}>{num(account[key])}</td>)}</tr>)}{data.trialAccounts.length ? <tr className="font-semibold"><th scope="row">Tổng cộng</th>{keys.map(key => <td key={key}>{num(data.trialAccounts.reduce((sum, item) => sum + item[key], 0))}</td>)}</tr> : <tr><td colSpan={7}>Chưa có journal.</td></tr>}</tbody></table>;
}
