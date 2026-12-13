"use client";

import { useState, type FormEvent } from "react";
import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { Bar, BarChart, CartesianGrid, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { authService } from "../../../services/finance/auth.service";
import { http, apiError } from "../../../services/http";
import { ReportFrame } from "../../../components/ui/ReportFrame";

type Kind = "channels" | "stores" | "inventory" | "customers";
type Field = { key: string; label: string; unit: string };
type Row = { category: string; name: string; evidence: string; values: Record<string, number | null> };
type Report = { shopCode: string; currency: string; month: string; version: number; updatedAt: string | null; updatedBy: string | null; definitionVersion: string; knownMonths: number; totalMonths: number; fields: Field[]; columns: Field[]; document: { rows: Row[] }; rows: Row[]; accumulated: Row[]; monthly: Array<{ month: string; rows: Row[] }>; sourceNote: string };
const format = new Intl.NumberFormat("vi-VN", { maximumFractionDigits: 2 });
const titles: Record<Kind, string> = { channels: "Hiệu quả kênh bán", stores: "Hiệu quả cửa hàng", inventory: "Nhóm hàng và tồn kho", customers: "Phân khúc khách hàng" };
const valueText = (value: number | null | undefined, unit: string) => value == null ? "—" : `${format.format(value)}${unit === "percent" ? "%" : ""}`;

function SourceEditor({ data, busy, save }: { data: Report; busy: boolean; save: (rows: Row[]) => void }) {
  const [rows, setRows] = useState(data.document.rows.map(row => ({ ...row, id: crypto.randomUUID(), values: { ...row.values } })));
  const patch = (id: string, change: Partial<Row>) => setRows(list => list.map(row => row.id === id ? { ...row, ...change } : row));
  function submit(event: FormEvent<HTMLFormElement>) { event.preventDefault(); save(rows.map(({ category, name, evidence, values }) => ({ category: category.trim(), name: name.trim(), evidence: evidence.trim(), values }))); }
  return <details className="finance-panel"><summary className="cursor-pointer font-medium">Nhập / sửa nguồn báo cáo tháng {data.month.slice(0, 7)}</summary><form className="mt-4 space-y-4" onSubmit={submit}>
    <p className="text-sm text-slate-500">Nhập đúng đơn vị {data.currency}, số đếm nguyên. Để trống khi chưa biết; nhập 0 khi nguồn xác nhận bằng 0. Khi sửa/xóa dòng, bản trước được lưu trong audit.</p>
    <fieldset disabled={busy} className="space-y-4">{rows.map((row, index) => <div className="rounded border border-slate-200 p-3" key={row.id}><div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
      <label className="text-sm">Nhóm phân tích<input className="finance-control mt-1" aria-label={`Nhóm dòng ${index + 1}`} value={row.category} maxLength={50} required onChange={e => patch(row.id, { category: e.target.value })}/></label>
      <label className="text-sm">Tên kênh / cửa hàng / phân khúc<input className="finance-control mt-1" aria-label={`Tên dòng ${index + 1}`} value={row.name} maxLength={150} required onChange={e => patch(row.id, { name: e.target.value })}/></label>
      <label className="text-sm">Tham chiếu nguồn<input className="finance-control mt-1" aria-label={`Nguồn dòng ${index + 1}`} value={row.evidence} maxLength={1000} required onChange={e => patch(row.id, { evidence: e.target.value })}/></label>
      {data.fields.map(field => <label className="text-sm" key={field.key}>{field.label}{field.unit === "money" ? ` (${data.currency})` : ""}<input className="finance-control mt-1" aria-label={`${field.label} dòng ${index + 1}`} type="number" min="0" max="1000000000000" step={field.unit === "count" ? "1" : "0.01"} value={row.values[field.key] ?? ""} onChange={e => patch(row.id, { values: { ...row.values, [field.key]: e.target.value === "" ? null : Number(e.target.value) } })}/></label>)}
    </div><button type="button" className="mt-3 text-sm text-red-700 underline" onClick={() => setRows(list => list.filter(item => item.id !== row.id))}>Bỏ dòng {index + 1}</button></div>)}
    <div className="flex flex-wrap gap-3"><button className="finance-button-secondary" type="button" disabled={rows.length >= 500} onClick={() => setRows(list => [...list, { id: crypto.randomUUID(), category: "Chung", name: "", evidence: "", values: {} }])}>Thêm dòng nguồn</button><button className="finance-button" type="submit">{busy ? "Đang lưu…" : "Lưu nguồn và tính lại"}</button></div></fieldset>
  </form></details>;
}
function SourceTable({ title, rows, columns, currency }: { title: string; rows: Row[]; columns: Field[]; currency: string }) {
  return <ReportFrame title={title} description={`Đơn vị tiền: ${currency}. Dấu — là thiếu nguồn hoặc mẫu số bằng 0.`} sourceLabel="Nguồn local" scrollHint><div className="finance-table-scroll" role="region" tabIndex={0} aria-label={title}>
    <table className="finance-table min-w-[1000px]"><thead><tr><th scope="col">Nhóm</th><th scope="col">Tên</th>{columns.map(field => <th scope="col" key={field.key}>{field.label}{field.unit === "money" ? ` (${currency})` : ""}</th>)}<th scope="col">Nguồn</th></tr></thead><tbody>{rows.map(row => <tr key={`${row.category}/${row.name}`}><td>{row.category}</td><th scope="row">{row.name}</th>{columns.map(field => <td key={field.key}>{valueText(row.values[field.key], field.unit)}</td>)}<td className="min-w-64 max-w-96 whitespace-normal break-words">{row.evidence}</td></tr>)}{!rows.length && <tr><td colSpan={columns.length + 3}>Chưa có dữ liệu nguồn cho kỳ này.</td></tr>}</tbody></table>
  </div></ReportFrame>;
}
export function RetailReport({ kind, tracking = false }: { kind: Kind; tracking?: boolean }) {
  const cache = useQueryClient();
  const session = useQuery({ queryKey: ["session"], queryFn: authService.me, retry: false });
  const [shop, setShop] = useState(""), [currency, setCurrency] = useState("VND"), [month, setMonth] = useState("2026-12"), [fromMonth, setFromMonth] = useState("2026-01");
  const [dimension, setDimension] = useState("");
  const shopCode = shop || session.data?.shops[0] || "";
  const valid = /^20\d{2}-(0[1-9]|1[0-2])$/.test(month) && (!tracking || /^20\d{2}-(0[1-9]|1[0-2])$/.test(fromMonth) && fromMonth <= month && fromMonth.slice(0, 4) === month.slice(0, 4));
  const params = { shopCode, currency, month: `${month}-01`, ...(tracking ? { fromMonth: `${fromMonth}-01` } : {}) };
  const key = ["finance", "retail", kind, shopCode, currency, month, tracking ? fromMonth : "year"];
  const query = useQuery({ queryKey: key, queryFn: () => http.get<Report>(`/finance/reports/retail/${kind}`, { params }).then(r => r.data), enabled: !!shopCode && valid, retry: false, refetchOnWindowFocus: false });
  const save = useMutation({ mutationFn: (rows: Row[]) => http.put(`/finance/reports/retail/${kind}`, { shopCode, currency, month: `${month}-01`, version: query.data?.version ?? 0, rows }), onSuccess: () => cache.invalidateQueries({ queryKey: ["finance", "retail"] }) });
  const download = useMutation({ mutationFn: () => http.get<Blob>(`/finance/reports/retail/${kind}/export.csv`, { params, responseType: "blob" }).then(r => r.data), onSuccess: blob => { const url = URL.createObjectURL(blob), link = document.createElement("a"); link.href = url; link.download = `finance-${kind}-${month}.csv`; link.click(); setTimeout(() => URL.revokeObjectURL(url), 1000); } });
  const data = query.data;
  const canEdit = session.data?.roles.some(role => ["Maker", "Controller", "Admin"].includes(role));
  const pick = (rows: Row[]) => dimension ? rows.filter(row => `${row.category}/${row.name}` === dimension) : rows;
  const dimensions = data ? [...new Map([...data.accumulated, ...data.rows].map(row => [`${row.category}/${row.name}`, row])).values()] : [];
  const chart = data?.monthly.map(item => ({ month: item.month, revenue: pick(item.rows).length && pick(item.rows).every(row => row.values.revenue != null) ? pick(item.rows).reduce((sum, row) => sum + (row.values.revenue ?? 0), 0) : null }));
  return <div className="space-y-5"><section className="finance-panel space-y-3"><div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
    <label className="text-sm">Shop<select className="finance-control mt-1" value={shopCode} disabled={save.isPending} onChange={e => { setShop(e.target.value); setDimension(""); }}>{session.data?.shops.map(id => <option key={id}>{id}</option>)}</select></label>
    <label className="text-sm">Tiền tệ<select className="finance-control mt-1" value={currency} disabled={save.isPending} onChange={e => setCurrency(e.target.value)}><option>VND</option><option>USD</option></select></label>
    {tracking && <label className="text-sm">Từ tháng<input className="finance-control mt-1" type="month" min={`${month.slice(0,4)}-01`} max={month} value={fromMonth} disabled={save.isPending} onChange={e => setFromMonth(e.target.value)}/></label>}
    <label className="text-sm">{tracking ? "Đến tháng" : "Tháng báo cáo"}<input className="finance-control mt-1" type="month" min="2000-01" max="2099-12" value={month} disabled={save.isPending} onChange={e => { setMonth(e.target.value); setFromMonth(`${e.target.value.slice(0,4)}-01`); }}/></label>
    <label className="text-sm">{kind === "customers" ? "Phân khúc" : "Kênh / cửa hàng / nhóm"}<select className="finance-control mt-1" value={dimension} onChange={e => setDimension(e.target.value)}><option value="">Tất cả các dòng</option>{dimensions.map(row => <option value={`${row.category}/${row.name}`} key={`${row.category}/${row.name}`}>{row.category} · {row.name}</option>)}</select></label>
  </div><div className="flex flex-wrap gap-3"><button className="finance-button-secondary" disabled={!valid || query.isFetching || save.isPending} onClick={() => void query.refetch()}>Tải lại nguồn</button><button className="finance-button" disabled={!data || download.isPending || !valid} onClick={() => download.mutate()}>{download.isPending ? "Đang xuất…" : "Xuất báo cáo CSV"}</button></div></section>
    {!valid && <p role="alert" className="finance-alert">Chọn khoảng tháng hợp lệ trong cùng năm.</p>}{query.isLoading && <p role="status">Đang tổng hợp nguồn…</p>}{query.isError && <p role="alert" className="finance-alert">{apiError(query.error)}</p>}{save.isError && <p role="alert" className="finance-alert">{apiError(save.error)}</p>}{download.isError && <p role="alert">{apiError(download.error)}</p>}{save.isSuccess && <p role="status">Đã lưu nguồn và tính lại báo cáo.</p>}
    {data && valid && <><section className="finance-panel space-y-2 text-sm"><p>{data.definitionVersion} · Có nguồn {data.knownMonths}/{data.totalMonths} tháng · Bản nguồn tháng v{data.version} · {data.updatedBy || "chưa ghi nhận"}</p><p>{data.sourceNote}</p>{kind === "customers" && <p>Nhóm tuổi và giới tính là hai cách phân tích cùng tập khách. Không cộng các nhóm phân tích với nhau. Lũy kế đếm khách-tháng.</p>}<p className="text-slate-500">Công thức dùng tổng nguồn và mẫu số thực tế, không lấy trung bình tỷ lệ từng dòng. Báo cáo này không điều chỉnh kho hoặc journal.</p></section>
      {canEdit && <SourceEditor key={`${kind}/${shopCode}/${currency}/${month}/${data.version}`} data={data} busy={save.isPending} save={rows => save.mutate(rows)}/>}
      <SourceTable title={`${titles[kind]} · ${month}`} rows={pick(data.rows)} columns={data.columns} currency={currency}/>
      <SourceTable title={`${tracking ? "Trong khoảng chọn" : "Lũy kế các tháng đã ghi nhận"} đến ${month}`} rows={pick(data.accumulated)} columns={data.columns.map(field => kind === "customers" && field.key === "customers" ? { ...field, label: "Khách-tháng" } : field.key === "area" ? { ...field, label: "Tổng m²-tháng có nguồn" } : field)} currency={currency}/>
      {(kind !== "customers" || dimension) && !!chart?.length && <ReportFrame sourceLabel="Nguồn local" title="Doanh thu theo tháng có nguồn" description={`Đơn vị ${currency}; chọn một phân khúc để tránh cộng trùng các nhóm khách.`}><div className="h-72 min-w-0 overflow-clip"><ResponsiveContainer width="100%" height="100%"><BarChart data={chart}><CartesianGrid stroke="var(--line)" vertical={false}/><XAxis dataKey="month"/><YAxis/><Tooltip formatter={value => valueText(typeof value === "number" ? value : null, "money")}/><Bar dataKey="revenue" name={`Doanh thu (${currency})`} fill="var(--brand)" isAnimationActive={false}/></BarChart></ResponsiveContainer></div></ReportFrame>}
    </>}
  </div>;
}
