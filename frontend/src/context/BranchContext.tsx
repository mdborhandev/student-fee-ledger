import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from "react";
import { api } from "../api/client";
import type { Branch } from "../api/types";

interface BranchContextValue {
  branches: Branch[];
  selectedBranch: Branch | null;
  selectedBranchId: string;
  setSelectedBranchId: (id: string) => void;
  loading: boolean;
  error: string | null;
  refreshBranches: () => Promise<Branch[]>;
}

const STORAGE_KEY = "sfl.selectedBranchId";

const BranchContext = createContext<BranchContextValue | undefined>(undefined);

export function BranchProvider({ children }: { children: ReactNode }) {
  const [branches, setBranches] = useState<Branch[]>([]);
  const [selectedBranchId, setSelectedBranchIdState] = useState<string>(
    () => localStorage.getItem(STORAGE_KEY) ?? "",
  );
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const setSelectedBranchId = useCallback((id: string) => {
    setSelectedBranchIdState(id);
    localStorage.setItem(STORAGE_KEY, id);
  }, []);

  const refreshBranches = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const list = await api.getBranches();
      setBranches(list);
      setSelectedBranchIdState((current) => {
        if (current && list.some((b) => b.id === current)) {
          return current;
        }
        const next = list[0]?.id ?? "";
        if (next) {
          localStorage.setItem(STORAGE_KEY, next);
        }
        return next;
      });
      return list;
    } catch (err) {
      setError(err instanceof Error ? err.message : "Failed to load branches.");
      return [];
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void refreshBranches();
  }, [refreshBranches]);

  const selectedBranch = useMemo(
    () => branches.find((b) => b.id === selectedBranchId) ?? null,
    [branches, selectedBranchId],
  );

  const value = useMemo(
    () => ({
      branches,
      selectedBranch,
      selectedBranchId,
      setSelectedBranchId,
      loading,
      error,
      refreshBranches,
    }),
    [branches, selectedBranch, selectedBranchId, setSelectedBranchId, loading, error, refreshBranches],
  );

  return <BranchContext.Provider value={value}>{children}</BranchContext.Provider>;
}

export function useBranch(): BranchContextValue {
  const ctx = useContext(BranchContext);
  if (!ctx) {
    throw new Error("useBranch must be used within a BranchProvider");
  }
  return ctx;
}
