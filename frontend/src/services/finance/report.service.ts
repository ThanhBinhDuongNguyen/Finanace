import { http } from "../http";
import type { Journal } from "./types";

export type LedgerReport = {
  snapshotAt: string; definitionVersion: string; sourceStatus: "Missing" | "Provisional" | "PostedLedger"; unknownCount: number;
  grossRevenue: number; deductions: number; netRevenue: number; cogs: number; operatingExpense: number; managementProfit: number; receivedCash: number;
  accounts: Array<{ accountCode: string; debit: number; credit: number }>;
  entries: Journal[];
};
export type JournalAmounts = {
  grossRevenue: number; deductions: number; netRevenue: number; cogs: number; sellingExpense: number; adminExpense: number; operatingExpense: number; grossProfit: number; managementProfit: number;
  grossMarginPercent: number | null; managementMarginPercent: number | null; cashIn: number; cashOut: number; cashNet: number; totalDebit: number; totalCredit: number; isBalanced: boolean;
  accounts: Array<{ accountCode: string; debit: number; credit: number; balance: number }>;
};
export type ManagementReport = {
  shopCode: string; currency: string; year: number; snapshotAt: string; timezone: string; definitionVersion: string;
  sourceStatus: "Missing" | "Provisional" | "PostedJournalsOnly"; unknownCount: number; openingBalanceStatus: string;
  months: Array<{ month: number; journalCount: number; unknownCount: number; matchedBankReceived: number | null; amounts: JournalAmounts | null }>;
  totals: JournalAmounts | null; priorJournalCount: number;
  trialAccounts: Array<{ accountCode: string; openingDebit: number; openingCredit: number; debit: number; credit: number; closingDebit: number; closingCredit: number }>;
};
export const reportService = {
  management: (params: { shopCode: string; currency: string; year: number }) => http.get<ManagementReport>("/finance/reports/management", { params }).then(response => response.data),
  exportManagement: (params: { shopCode: string; currency: string; year: number }) => http.get<Blob>("/finance/reports/management.csv", { params, responseType: "blob" }).then(response => response.data),
  ledger: (params: { shopCode: string; currency: string; period: string }) => http.get<LedgerReport>("/finance/reports/ledger", { params }).then((response) => response.data),
  exportJournals: (shopCode: string, filters?: { currency: string; period: string }) => http.get<Blob>("/finance/reports/journals.csv", { params: { shopCode, ...filters }, responseType: "blob" }).then((response) => response.data),
};
