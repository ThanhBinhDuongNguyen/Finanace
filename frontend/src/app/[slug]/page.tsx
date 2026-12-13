import { ManagementReport } from "../../features/finance-operations/components/ManagementReport";
import { notFound } from "next/navigation";
import { FinanceShell } from "../../components/layout/FinanceShell";
import { ChannelReport } from "../../features/channels/components/ChannelReport";
import { StoreReport } from "../../features/stores/components/StoreReport";
import { StoreTrackingReport } from "../../features/store-tracking/components/StoreTrackingReport";
import { InventoryGroupReport } from "../../features/inventory-groups/components/InventoryGroupReport";
import { CustomerReport } from "../../features/customers/components/CustomerReport";
import { FinanceOperations } from "../../features/finance-operations/components/FinanceOperations";
import { financeNavigation } from "../../routes/navigation";

type ReportPageProps = { params: Promise<{ slug: string }> };

export function generateStaticParams() {
  return financeNavigation.filter((item) => item.slug !== "overview").map((item) => ({ slug: item.slug }));
}

export default async function ReportPage({ params }: ReportPageProps) {
  const { slug } = await params;
  const report = financeNavigation.find((item) => item.slug === slug);
  if (!report || slug === "overview") notFound();

  let content = <div className="rounded-xl border border-blue-200 bg-blue-50 px-4 py-3 text-sm text-blue-950">Trang <strong>{report.label}</strong> sẽ được triển khai theo ảnh tiếp theo.</div>;
  if (slug === "lai-lo") content = <ManagementReport view="profit" />;
  if (slug === "can-doi-ke-toan") content = <ManagementReport view="trial" />;
  if (slug === "luu-chuyen-tien") content = <ManagementReport view="cash" />;
  if (slug === "suc-khoe-tai-chinh") content = <ManagementReport view="quality" />;
  if (slug === "kenh-ban") content = <ChannelReport />;
  if (slug === "cua-hang") content = <StoreReport />;
  if (slug === "theo-doi-cua-hang") content = <StoreTrackingReport />;
  if (slug === "nhom-hang-ton-kho") content = <InventoryGroupReport />;
  if (slug === "khach-hang") content = <CustomerReport />;
  if (slug === "van-hanh-finance") content = <FinanceOperations />;

  return <FinanceShell>{content}</FinanceShell>;
}
