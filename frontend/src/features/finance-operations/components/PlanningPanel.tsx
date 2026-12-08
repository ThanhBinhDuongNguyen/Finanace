"use client";

import { useState, type FormEvent, type ReactNode } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { apiError, http } from "../../../services/http";

type Scope = { shopCode: string; currency: string; canEdit: boolean };
type Sheet<T, R> = { version: number; updatedAt: string | null; document: T; report: R };
type CashEntry = { date: string; direction: "In" | "Out"; amount: number; description: string };
type CashDraft = { weekStart: string; openingBalance: number; minimumBalance: number; entries: CashEntry[] };
type CashWeek = { start: string; end: string; openingBalance: number; inflow: number; outflow: number; closingBalance: number; belowMinimum: boolean };
type DailyRow = {
  date: string; orders: number; units: number; revenue: number; paymentFees: number;
  adSpend: number; cogs: number; refunds: number; operatingCost: number;
};
type DailyDraft = { month: string; rows: DailyRow[] };
type Totals = {
  orders: number; units: number; revenue: number; netAfterFees: number; adSpend: number; cogs: number;
  refunds: number; operatingCost: number; aov: number | null; cpa: number | null; roas: number | null;
  profit: number; marginPercent: number | null;
};
type DailyReport = { days: { date: string; totals: Totals | null }[]; total: Totals | null };
const input = "finance-control";
const button = "finance-button";
const cell = "whitespace-nowrap px-3 py-2 text-right tabular-nums";
const fmt = new Intl.NumberFormat("vi-VN", { maximumFractionDigits: 2 });
const money = (value: number | null) => value === null ? "—" : fmt.format(value);
const dateLabel = (date: string) => date.split("-").reverse().join("/");
const stepFor = (currency: string) => currency === "VND" ? 1 : 0.01;
const todayMonth = () => new Intl.DateTimeFormat("sv-SE", {
  year: "numeric", month: "2-digit", timeZone: "Asia/Ho_Chi_Minh",
}).format(new Date());

function useSheet<T extends object, R>(scope: Scope, kind: "cash" | "daily", month?: string) {
  const client = useQueryClient();
  const params = { shopCode: scope.shopCode, currency: scope.currency, ...(month ? { month } : {}) };
  const key = ["finance", "planning", kind, scope.shopCode, scope.currency, month] as const;
  const route = `/finance/planning/${kind}`;
  const query = useQuery({
    queryKey: key, retry: false, refetchOnWindowFocus: false,
    queryFn: () => http.get<Sheet<T, R>>(route, { params }).then(({ data }) => data),
  });
  const save = useMutation({
    mutationFn: (document: T) => http.put<Sheet<T, R>>(route, {
      ...document, ...params, version: query.data?.version ?? 0,
    }).then(({ data }) => data),
    onSuccess: (sheet) => client.setQueryData(key, sheet),
  });
  return { query, save };
}

function LoadStatus({ error, onRetry }: { error?: unknown; onRetry: () => void }) {
  return error
    ? <p role="alert" className="text-sm text-red-700">{apiError(error)} <button type="button" className="underline" onClick={onRetry}>Tải lại</button></p>
    : <p role="status" className="text-sm text-slate-500">Đang tải số liệu…</p>;
}
function SaveStatus({ error, success, reload }: { error: unknown; success: boolean; reload: () => void }) {
  if (error) return <p role="alert" className="text-sm text-red-700">{apiError(error)} <button type="button" className="underline" onClick={reload}>Tải bản đã lưu</button></p>;
  return success ? <p role="status" className="text-sm text-emerald-700">Đã lưu và tính lại bảng.</p> : null;
}
function Label({ children, text }: { children: ReactNode; text: string }) {
  return <label className="block text-sm font-medium text-slate-700"><span className="mb-1 block">{text}</span>{children}</label>;
}

function CashEditor({ draft, currency, busy, save }: { draft: CashDraft; currency: string; busy: boolean; save: (value: CashDraft) => void }) {
  const [entries, setEntries] = useState(draft.entries.map((entry, id) => ({ ...entry, id })));
  const [nextId, setNextId] = useState(entries.length);
  const change = (id: number, patch: Partial<CashEntry>) =>
    setEntries(rows => rows.map(row => row.id === id ? { ...row, ...patch } : row));
  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    save({ weekStart: String(form.get("weekStart")), openingBalance: Number(form.get("openingBalance")),
      minimumBalance: Number(form.get("minimumBalance")),
      entries: entries.map(({ date, direction, amount, description }) => ({ date, direction, amount, description })) });
  }
  return <form onSubmit={submit} className="space-y-4">
    <fieldset disabled={busy} className="space-y-4">
      <div className="grid gap-3 sm:grid-cols-3">
        <Label text="Bắt đầu từ thứ Hai"><input name="weekStart" type="date" className={input} defaultValue={draft.weekStart} required /></Label>
        <Label text={`Số dư đầu kỳ (${currency})`}><input name="openingBalance" type="number" step={stepFor(currency)} className={input} defaultValue={draft.openingBalance} required /></Label>
        <Label text={`Số dư tối thiểu (${currency})`}><input name="minimumBalance" type="number" min="0" step={stepFor(currency)} className={input} defaultValue={draft.minimumBalance} required /></Label>
      </div>
      <p className="text-xs text-slate-500">Khi dời tuần bắt đầu, nhập số dư ngân hàng tương ứng với ngày mới. Các dòng ngoài 13 tuần vẫn được lưu.</p>
      {entries.map(row => <div key={row.id} className="grid items-end gap-2 rounded bg-slate-50 p-3 sm:grid-cols-[1fr_5rem_1fr_2fr_auto]">
        <Label text="Ngày dự kiến"><input type="date" required value={row.date} className={input} onChange={e => change(row.id, { date: e.target.value })} /></Label>
        <Label text="Chiều tiền"><select className={input} value={row.direction} onChange={e => change(row.id, { direction: e.target.value as CashEntry["direction"] })}><option value="In">Thu</option><option value="Out">Chi</option></select></Label>
        <Label text="Số tiền"><input type="number" required step={stepFor(currency)} min={stepFor(currency)} value={row.amount || ""} className={input} onChange={e => change(row.id, { amount: Number(e.target.value) })} /></Label>
        <Label text="Diễn giải"><input value={row.description} className={input} required maxLength={200} onChange={e => change(row.id, { description: e.target.value })} /></Label>
        <button type="button" className="px-2 py-2 text-sm text-red-700" aria-label={`Bỏ khoản ngày ${dateLabel(row.date)}`} onClick={() => setEntries(rows => rows.filter(item => item.id !== row.id))}>Bỏ dòng</button>
      </div>)}
      <div className="flex flex-wrap gap-3">
        <button type="button" className={button} disabled={entries.length >= 1000} onClick={() => {
          setEntries(rows => [...rows, { id: nextId, date: "", direction: "In", amount: 0, description: "" }]);
          setNextId(nextId + 1);
        }}>Thêm khoản thu/chi</button>
        <button className={button} type="submit">{busy ? "Đang lưu…" : "Lưu và tính dự báo"}</button>
      </div>
    </fieldset>
  </form>;
}

function CashPanel(scope: Scope) {
  const { query, save } = useSheet<CashDraft, CashWeek[]>(scope, "cash");
  if (!query.data) return <LoadStatus error={query.error} onRetry={() => void query.refetch()} />;
  const { document, report, version } = query.data;
  const risk = report.find(week => week.belowMinimum);
  return <div className="space-y-4">
    <p className="text-sm text-slate-600">Dự báo từ các khoản nhập tay. Đơn vị {scope.currency}.</p>
    {scope.canEdit && <CashEditor key={version} draft={document} currency={scope.currency} busy={save.isPending} save={value => save.mutate(value)} />}
    <SaveStatus error={save.error} success={save.isSuccess} reload={() => void query.refetch()} />
    <p className={risk ? "rounded bg-red-50 p-3 text-sm text-red-800" : "text-sm text-slate-600"} role="status">
      {version === 0 ? "Chưa có số dư và lịch thu chi đã lưu." : risk ? `Tuần đầu dưới ngưỡng: ${dateLabel(risk.start)}. Số dư dự kiến ${money(risk.closingBalance)} ${scope.currency}.` : "Chưa có tuần dưới ngưỡng trong bản dự báo đã lưu."}
    </p>
    {version > 0 && <div className="overflow-x-auto rounded-lg border border-slate-200" tabIndex={0} role="region" aria-label="Bảng số dư 13 tuần">
      <table className="min-w-[640px] w-full text-sm"><thead className="bg-slate-50 text-slate-700"><tr>
        {["Tuần", "Đầu tuần", "Thu", "Chi", "Cuối tuần", "Ngưỡng"].map(label => <th key={label} scope="col" className={cell}>{label}</th>)}
      </tr></thead><tbody>{report.map(week => <tr key={week.start} className={week.belowMinimum ? "border-t border-slate-100 bg-red-50" : "border-t border-slate-100"}>
        <th scope="row" className="whitespace-nowrap px-3 py-2 text-left font-medium">{dateLabel(week.start)} – {dateLabel(week.end)}</th>
        {[week.openingBalance, week.inflow, week.outflow, week.closingBalance].map((value, i) => <td key={i} className={cell}>{money(value)}</td>)}
        <td className={cell}>{week.belowMinimum ? "Dưới ngưỡng" : "—"}</td>
      </tr>)}</tbody></table>
    </div>}
  </div>;
}

const dailyFields: { key: Exclude<keyof DailyRow, "date">; label: string }[] = [
  { key: "orders", label: "Đơn" }, { key: "units", label: "Sản phẩm" }, { key: "revenue", label: "Doanh thu trước phí và hoàn" },
  { key: "paymentFees", label: "Phí thanh toán" }, { key: "adSpend", label: "Quảng cáo" }, { key: "cogs", label: "Giá vốn" },
  { key: "refunds", label: "Hoàn tiền" }, { key: "operatingCost", label: "Chi phí vận hành" },
];

function ProfitCells({ totals }: { totals: Totals | null }) {
  if (!totals) return <td colSpan={13} className="px-3 py-2 text-left text-slate-500">Chưa nhập</td>;
  const fields = [totals.orders, totals.units, totals.revenue, totals.netAfterFees, totals.adSpend, totals.cogs,
    totals.refunds, totals.operatingCost, totals.aov, totals.cpa, totals.roas];
  return <>{fields.map((value, i) => <td key={i} className={cell}>{money(value)}{i === 10 && value !== null ? "×" : ""}</td>)}
    <td className={`${cell} font-semibold ${totals.profit < 0 ? "text-red-700" : "text-emerald-700"}`}>{money(totals.profit)}</td>
    <td className={cell}>{money(totals.marginPercent)}{totals.marginPercent !== null ? "%" : ""}</td></>;
}
function DailyPanel({ month, ...scope }: Scope & { month: string }) {
  const { query, save } = useSheet<DailyDraft, DailyReport>(scope, "daily", month + "-01");
  const [day, setDay] = useState(month + "-01");
  if (!query.data) return <LoadStatus error={query.error} onRetry={() => void query.refetch()} />;
  const { version, document, report } = query.data;
  const savedRow = document.rows.find(row => row.date === day);
  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    const entries = Object.fromEntries(dailyFields.map(({ key }) => [key, Number(form.get(key))])) as Omit<DailyRow, "date">;
    const rows = [...document.rows.filter(row => row.date !== day), { date: day, ...entries }].sort((a, b) => a.date.localeCompare(b.date));
    save.mutate({ month: document.month, rows });
  }
  return <div className="space-y-4">
    <p className="text-sm text-slate-600">Nhập tổng đã kiểm tra cho từng ngày theo {scope.currency}. CPA tính trên số đơn. Ngày bỏ trống vẫn hiển thị là chưa nhập.</p>
    {scope.canEdit && <form onSubmit={submit} key={`${day}:${version}`}>
      <fieldset disabled={save.isPending} className="grid gap-3 sm:grid-cols-3 lg:grid-cols-5">
        <Label text="Ngày ghi số liệu"><select className={input} value={day} onChange={e => setDay(e.target.value)}>
          {report.days.map(row => <option key={row.date} value={row.date}>{dateLabel(row.date)}</option>)}
        </select></Label>
        {dailyFields.map(field => <Label text={field.label} key={field.key}><input name={field.key} type="number" min="0" required
          step={field.key === "orders" || field.key === "units" ? 1 : stepFor(scope.currency)} className={input} defaultValue={savedRow?.[field.key] ?? ""} /></Label>)}
        <button type="submit" className={`${button} self-end`}>{save.isPending ? "Đang lưu…" : "Lưu số liệu ngày"}</button>
      </fieldset></form>}
    <SaveStatus error={save.error} success={save.isSuccess} reload={() => void query.refetch()} />
    <div className="overflow-x-auto rounded-lg border border-slate-200" tabIndex={0} role="region" aria-label="Bảng lãi lỗ theo ngày">
      <table className="min-w-[1240px] w-full text-sm"><thead className="bg-amber-50 text-slate-700"><tr>
        {["Ngày", "Đơn", "SP", "Doanh thu", "Sau phí TT", "Quảng cáo", "Giá vốn", "Hoàn tiền", "Vận hành", "AOV", "CPA", "ROAS", "Lãi", "Biên lãi"].map(label => <th key={label} scope="col" className={cell}>{label}</th>)}
      </tr></thead><tbody><tr className="border-t border-slate-200 bg-sky-50 font-semibold"><th scope="row" className="whitespace-nowrap px-3 py-2 text-left">Tổng ngày đã nhập</th><ProfitCells totals={report.total} /></tr>
      {report.days.map(row => <tr key={row.date} className={`border-t border-slate-100 ${row.date === day ? "bg-slate-50" : ""}`}>
        <th scope="row" className="whitespace-nowrap px-3 py-2 text-left font-medium">{scope.canEdit
          ? <button type="button" className="text-blue-800 hover:underline" onClick={() => setDay(row.date)}>{dateLabel(row.date)}</button>
          : dateLabel(row.date)}</th><ProfitCells totals={row.totals} />
      </tr>)}</tbody></table>
    </div>
  </div>;
}

export function PlanningPanel(scope: Scope) {
  const [view, setView] = useState<"cash" | "daily">("cash");
  const [month, setMonth] = useState(todayMonth);
  if (!["VND", "USD"].includes(scope.currency)) return <p className="text-sm text-slate-600">Chọn VND hoặc USD để mở kế hoạch.</p>;
  return <div className="space-y-4">
    <div className="flex flex-wrap items-end gap-3">
      <button type="button" className={button} aria-pressed={view === "cash"} onClick={() => setView("cash")}>Dòng tiền 13 tuần</button>
      <button type="button" className={button} aria-pressed={view === "daily"} onClick={() => setView("daily")}>Lãi lỗ theo ngày</button>
      {view === "daily" && <Label text="Tháng lập bảng"><input type="month" className={input} value={month} onChange={e => setMonth(e.target.value)} /></Label>}
    </div>
    <div hidden={view !== "cash"}><CashPanel {...scope} /></div>
    {view === "daily" && month && <DailyPanel key={month} {...scope} month={month} />}
  </div>;
}
