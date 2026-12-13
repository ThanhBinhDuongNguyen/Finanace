import { http } from "../http";
import type { BankTransaction, BankTransactionInput, Payout, PayoutInput, ReconciliationCase, ReconciliationResult } from "./types";

export type ReconciliationInput = { payoutId:string; bankTransactionId:string; tolerance:number; evidence:string; proposedBy:string; reason:string; expectedVersion?:number; banks?:Array<{bankTransactionId:string;amount:number}>; allocations:Array<{importLineId:string;amount:number;orderLineId?:string}> };

export const reconciliationService = {
  updateCase: (id:string,payload:ReconciliationInput) => http.put<ReconciliationResult>(`/finance/reconciliation/cases/${id}`,payload).then(response=>response.data),
  createPayout: (payload: PayoutInput) => http.post("/finance/reconciliation/payouts", payload),
  listPayouts: () => http.get<Payout[]>("/finance/reconciliation/payouts").then((response) => response.data),
  createBankTransaction: (payload: BankTransactionInput) => http.post("/finance/reconciliation/bank-transactions", payload),
  listBankTransactions: () => http.get<BankTransaction[]>("/finance/reconciliation/bank-transactions").then((response) => response.data),
  createCase: (payload: ReconciliationInput) => http.post<ReconciliationResult>("/finance/reconciliation/cases", payload).then(response => response.data),
  policies: () => http.get<Array<{ currency: string; amount: number; effectiveFrom: string; effectiveTo: string }>>("/finance/controls/policies").then(response => response.data),
  confirm: (id: string, reviewer: string, expectedVersion:number) => http.post<ReconciliationResult>(`/finance/reconciliation/cases/${id}/confirm?expectedVersion=${expectedVersion}`, JSON.stringify(reviewer), { headers: { "Content-Type": "application/json" } }).then((response) => response.data),
  listCases: () => http.get<ReconciliationCase[]>("/finance/reconciliation/cases").then((response) => response.data),
};
