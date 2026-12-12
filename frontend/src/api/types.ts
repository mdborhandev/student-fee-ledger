export interface Branch {
  id: string;
  code: string;
  name: string;
}

export interface Course {
  id: string;
  name: string;
  currentFee: number;
}

export interface Program {
  id: string;
  name: string;
  courses: Course[];
}

export interface EnrollmentCourse {
  courseId: string;
  courseName: string;
  originalFee: number;
  discountAmount: number;
  payableAmount: number;
}

export interface Reversal {
  id: string;
  reason: string;
  reversedAtUtc: string;
  reversedBranchId: string;
  reversedBranchName: string;
  amount: number;
}

export type PaymentStatus = "COMPLETED" | "REVERSED";

export interface Payment {
  id: string;
  studentId: string;
  receiptNumber: string;
  amount: number;
  receivedAtUtc: string;
  receivingBranchId: string;
  receivingBranchName: string;
  status: PaymentStatus;
  reversal: Reversal | null;
}

export interface StudentListItem {
  id: string;
  name: string;
  mobile: string;
  programName: string;
  branchName: string;
  totalPayable: number;
  totalCollected: number;
  currentDue: number;
}

export interface StudentDetail {
  id: string;
  name: string;
  mobile: string;
  branchId: string;
  branchName: string;
  programId: string;
  programName: string;
  discountPercentage: number;
  courses: EnrollmentCourse[];
  totalFee: number;
  totalDiscount: number;
  totalPayable: number;
  totalCollected: number;
  currentDue: number;
  payments: Payment[];
}

export type CollectionLineType = "PAYMENT" | "REVERSAL";

export interface CollectionLine {
  type: CollectionLineType;
  receiptNumber: string;
  studentName: string;
  amount: number;
  signedAmount: number;
  timestampUtc: string;
  paymentId: string;
  reversalReason: string | null;
}

export interface CollectionReport {
  branchId: string;
  branchName: string;
  date: string;
  totalPayments: number;
  totalReversals: number;
  netCollection: number;
  lines: CollectionLine[];
}

export interface ProgramDue {
  programName: string;
  totalPayable: number;
  totalCollected: number;
  totalDue: number;
  studentCount: number;
}

export interface BranchDueReport {
  branchId: string;
  branchName: string;
  totalDue: number;
  totalPayable: number;
  totalCollected: number;
  studentCount: number;
  programs: ProgramDue[];
}

export interface EnrollmentRequest {
  name: string;
  mobile: string;
  branchId: string;
  programId: string;
  courseIds: string[];
  discountPercentage: number;
}

export interface PaymentRequest {
  amount: number;
  branchId: string;
  receivedAt?: string;
  idempotencyKey?: string;
}

export interface ReversalRequest {
  reason: string;
  reversedBranchId?: string;
  idempotencyKey?: string;
}
