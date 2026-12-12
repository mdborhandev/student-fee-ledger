export interface PreviewCourseInput {
  courseId: string;
  courseName: string;
  fee: number;
}

export interface PreviewAllocation {
  courseId: string;
  courseName: string;
  originalFee: number;
  discountAmount: number;
  payableAmount: number;
}

export interface PreviewResult {
  courses: PreviewAllocation[];
  totalFee: number;
  totalDiscount: number;
  totalPayable: number;
}

/**
 * Mirrors the backend's half-up total discount + largest-remainder per-course split.
 * Uses integer hundredths for the percentage to avoid floating point drift.
 * The server response is always authoritative; this is only a live preview.
 */
export function previewAllocation(courses: PreviewCourseInput[], percentage: number): PreviewResult {
  if (courses.length === 0) {
    return { courses: [], totalFee: 0, totalDiscount: 0, totalPayable: 0 };
  }

  const pctHundredths = Math.round(percentage * 100);
  const totalFee = courses.reduce((sum, c) => sum + c.fee, 0);
  const totalDiscount = Math.round((totalFee * pctHundredths) / 10000);

  const floors = courses.map((c) => Math.floor((c.fee * pctHundredths) / 10000));
  const fractions = courses.map((c, i) => (c.fee * pctHundredths) / 10000 - floors[i]);

  let remainder = totalDiscount - floors.reduce((s, v) => s + v, 0);
  if (remainder > 0) {
    const order = courses
      .map((_, i) => i)
      .sort((a, b) => fractions[b] - fractions[a] || a - b);
    for (let k = 0; k < remainder && k < order.length; k++) {
      floors[order[k]] += 1;
    }
  }

  const allocations = courses.map((c, i) => {
    const discount = Math.min(Math.max(floors[i], 0), c.fee);
    return {
      courseId: c.courseId,
      courseName: c.courseName,
      originalFee: c.fee,
      discountAmount: discount,
      payableAmount: c.fee - discount,
    };
  });

  return {
    courses: allocations,
    totalFee,
    totalDiscount,
    totalPayable: allocations.reduce((s, a) => s + a.payableAmount, 0),
  };
}
