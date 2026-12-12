import type {
  Branch,
  BranchDueReport,
  CollectionReport,
  EnrollmentRequest,
  Payment,
  PaymentRequest,
  Program,
  ReversalRequest,
  StudentDetail,
  StudentListItem,
} from "./types";

const API_BASE = (import.meta.env.VITE_API_URL ?? "http://localhost:8080").replace(/\/$/, "");

export class ApiError extends Error {
  code: string;
  status: number;
  details?: unknown;

  constructor(message: string, code: string, status: number, details?: unknown) {
    super(message);
    this.name = "ApiError";
    this.code = code;
    this.status = status;
    this.details = details;
  }
}

async function request<T>(path: string, options: RequestInit = {}): Promise<T> {
  const headers: Record<string, string> = {
    Accept: "application/json",
    ...(options.headers as Record<string, string> | undefined),
  };
  if (options.body !== undefined) {
    headers["Content-Type"] = "application/json";
  }

  let response: Response;
  try {
    response = await fetch(`${API_BASE}${path}`, { ...options, headers });
  } catch {
    throw new ApiError(
      "Cannot reach the server. Check your connection and that the backend is running.",
      "SERVER_UNAVAILABLE",
      0,
    );
  }

  if (response.status === 204) {
    return undefined as T;
  }

  const text = await response.text();
  let body: unknown = undefined;
  if (text) {
    try {
      body = JSON.parse(text);
    } catch {
      body = undefined;
    }
  }

  if (!response.ok) {
    const err = (body as { error?: { code?: string; message?: string; details?: unknown } } | undefined)?.error;
    throw new ApiError(
      err?.message ?? `Request failed with status ${response.status}.`,
      err?.code ?? "REQUEST_FAILED",
      response.status,
      err?.details,
    );
  }

  return body as T;
}

export const api = {
  getBranches: () => request<Branch[]>("/branches"),

  createBranch: (name: string, code?: string) =>
    request<Branch>("/branches", { method: "POST", body: JSON.stringify({ name, code: code || null }) }),

  getPrograms: () => request<Program[]>("/programs"),

  createProgram: (name: string, courses: { name: string; fee: number }[]) =>
    request<Program>("/programs", { method: "POST", body: JSON.stringify({ name, courses }) }),

  updateCourseFee: (courseId: string, fee: number) =>
    request<{ id: string; name: string; currentFee: number }>(`/courses/${courseId}`, {
      method: "PATCH",
      body: JSON.stringify({ fee }),
    }),

  enrollStudent: (payload: EnrollmentRequest) =>
    request<StudentDetail>("/students", { method: "POST", body: JSON.stringify(payload) }),

  getStudents: (search?: string) => {
    const q = search && search.trim() ? `?search=${encodeURIComponent(search.trim())}` : "";
    return request<StudentListItem[]>(`/students${q}`);
  },

  getStudent: (studentId: string) => request<StudentDetail>(`/students/${studentId}`),

  receivePayment: (studentId: string, payload: PaymentRequest) =>
    request<Payment>(`/students/${studentId}/payments`, {
      method: "POST",
      body: JSON.stringify(payload),
    }),

  reversePayment: (paymentId: string, payload: ReversalRequest) =>
    request<Payment>(`/payments/${paymentId}/reversal`, {
      method: "POST",
      body: JSON.stringify(payload),
    }),

  getCollections: (branchId: string, date: string) =>
    request<CollectionReport>(`/branches/${branchId}/collections?date=${encodeURIComponent(date)}`),

  getBranchDues: (branchId: string) => request<BranchDueReport>(`/branches/${branchId}/dues`),
};
