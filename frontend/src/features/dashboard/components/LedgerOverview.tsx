"use client";

import { useState } from "react";
import { useQuery } from "@tanstack/react-query";
import { authService } from "../../../services/finance/auth.service";
import { LedgerReportPanel } from "../../finance-operations/components/LedgerReportPanel";

export function LedgerOverview() {
  const session = useQuery({ queryKey: ["session"], queryFn: authService.me, retry: false });
  const [shop, setShop] = useState("");
  const [period, setPeriod] = useState("");
  const [currency, setCurrency] = useState("VND");
  const shopCode = shop || session.data?.shops[0] || "";
  return <section className="finance-panel" aria-labelledby="ledger-overview-heading">
    <div className="mb-4 flex flex-wrap items-center justify-between gap-3"><h2 id="ledger-overview-heading" className="font-semibold">Kết quả từ sổ quản trị</h2><span className="finance-status" data-tone="info">Dữ liệu API</span></div>
    <div className="mb-5 grid gap-3 sm:grid-cols-3">
      <label className="text-sm">Shop được cấp<select className="finance-control mt-1" value={shopCode} onChange={event => setShop(event.target.value)}>{session.data?.shops.map(value => <option key={value}>{value}</option>)}</select></label>
      <label className="text-sm">Kỳ báo cáo<input className="finance-control mt-1" type="month" value={period} onChange={event => setPeriod(event.target.value)} /></label>
      <label className="text-sm">Tiền tệ<input className="finance-control mt-1" maxLength={3} pattern="[A-Z]{3}" value={currency} onChange={event => setCurrency(event.target.value.toUpperCase())} /></label>
    </div>
    <LedgerReportPanel shopCode={shopCode} period={period} currency={currency} />
  </section>;
}
