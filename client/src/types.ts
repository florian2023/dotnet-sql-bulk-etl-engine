export interface ParsedAccountRow {
  rowNumber: number;
  accountCode: string;
  companyName: string;
  billingEmail: string;
  creditLimit: number;
  regionCode: string;
  isValid: boolean;
  errors: string[];
}

export interface BatchMetrics {
  totalRows: number;
  validCount: number;
  deadLetterCount: number;
}
