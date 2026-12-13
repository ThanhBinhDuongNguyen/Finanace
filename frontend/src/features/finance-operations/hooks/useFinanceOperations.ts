"use client";
import {accessCan} from "../../../access/AccessShell";

import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query";
import { authService } from "../../../services/finance/auth.service";
import { importService } from "../../../services/finance/import.service";
import { reconciliationService } from "../../../services/finance/reconciliation.service";
import { exceptionService } from "../../../services/finance/exception.service";
import { ledgerService } from "../../../services/finance/ledger.service";
import { classificationService } from "../../../services/finance/classification.service";

export function useFinanceOperations() {
  const cache = useQueryClient();
  const session = useQuery({ queryKey: ["session"], queryFn: authService.me, retry: false });
  const enabled = !!session.data;
  const imports = useQuery({ queryKey: ["finance", "imports"], queryFn: importService.list, enabled: enabled && (accessCan("imports") || accessCan("classification") || accessCan("reconciliation")) });
  const payouts = useQuery({ queryKey: ["finance", "payouts"], queryFn: reconciliationService.listPayouts, enabled: enabled && (accessCan("reconciliation")) });
  const banks = useQuery({ queryKey: ["finance", "banks"], queryFn: reconciliationService.listBankTransactions, enabled: enabled && (accessCan("reconciliation")) });
  const cases = useQuery({ queryKey: ["finance", "cases"], queryFn: reconciliationService.listCases, enabled: enabled && (accessCan("reconciliation")) });
  const exceptions = useQuery({ queryKey: ["finance", "exceptions"], queryFn: exceptionService.list, enabled: enabled && (accessCan("exceptions")) });
  const journals = useQuery({ queryKey: ["finance", "journals"], queryFn: ledgerService.list, enabled: enabled && (accessCan("ledger")) });
  const mappings = useQuery({ queryKey: ["finance", "mappings"], queryFn: classificationService.listMappings, enabled: enabled && (accessCan("classification") || accessCan("reconciliation")) });
  const classified = useQuery({ queryKey: ["finance", "classified"], queryFn: classificationService.listTransactions, enabled: enabled && (accessCan("classification") || accessCan("reconciliation")) });
  const login = useMutation({ mutationFn: authService.login, onSuccess: async (data) => { cache.removeQueries({ queryKey: ["finance"] }); cache.setQueryData(["session"], data); } });
  const logout = useMutation({ mutationFn: authService.logout, onSuccess: () => { cache.clear(); window.location.reload(); } });
  const action = useMutation({ mutationFn: (run: () => Promise<unknown>) => run(), onSuccess: () => cache.invalidateQueries({ queryKey: ["finance"] }) });
  return { session, imports, payouts, banks, cases, exceptions, journals, mappings, classified, login, logout, action };
}
