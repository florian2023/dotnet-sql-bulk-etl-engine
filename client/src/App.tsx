import React, { useMemo, useState } from 'react';
import { BatchMetrics, ParsedAccountRow } from './types';

const ALLOWED_REGIONS = new Set(['APAC', 'EMEA', 'NA', 'LATAM', 'IN-WEST', 'IN-SOUTH']);
const EMAIL_REGEX = /^[^@\s]+@[^@\s]+\.[^@\s]+$/;

const INITIAL_CSV = `AccountCode,CompanyName,BillingEmail,CreditLimit,RegionCode,IsActive
ACC-1001,Konkan Logistics Pvt Ltd,billing@konkanlogistics.in,250000.00,IN-WEST,true
ACC-1002,Sahyadri Cloud Systems,ap@sahyadricloud.io,500000.00,IN-SOUTH,true
ACC-1003,Invalid Email Corp,not-an-email,10000.00,APAC,true
ACC-1001,Duplicate Account Code,dup@konkanlogistics.in,150000.00,IN-WEST,true
ACC-1004,Nordic Freight AB,invoices@nordicfreight.se,750000.00,EMEA,true`;

export default function App() {
  const [rawCsv, setRawCsv] = useState<string>(INITIAL_CSV);

  const parsedRows: ParsedAccountRow[] = useMemo(() => {
    const lines = rawCsv.split(/\r?\n/).filter((l) => l.trim().length > 0);
    const seenCodes = new Set<string>();

    return lines.slice(1).map((line, idx) => {
      const cols = line.split(',').map((c) => c.trim());
      const errors: string[] = [];
      const [code = '', company = '', email = '', creditRaw = '0', region = ''] = cols;

      if (!code) errors.push('Missing AccountCode');
      else if (seenCodes.has(code.toUpperCase())) errors.push(`Duplicate AccountCode '${code}'`);
      else seenCodes.add(code.toUpperCase());

      if (!EMAIL_REGEX.test(email)) errors.push('Invalid BillingEmail');
      const credit = Number(creditRaw);
      if (Number.isNaN(credit) || credit < 0) errors.push('Invalid CreditLimit');
      if (!ALLOWED_REGIONS.has(region.toUpperCase())) errors.push(`Unsupported Region '${region}'`);

      return {
        rowNumber: idx + 2,
        accountCode: code.toUpperCase(),
        companyName: company,
        billingEmail: email.toLowerCase(),
        creditLimit: Number.isNaN(credit) ? 0 : credit,
        regionCode: region.toUpperCase(),
        isValid: errors.length === 0,
        errors,
      };
    });
  }, [rawCsv]);

  const metrics: BatchMetrics = useMemo(() => {
    const validCount = parsedRows.filter((r) => r.isValid).length;
    return {
      totalRows: parsedRows.length,
      validCount,
      deadLetterCount: parsedRows.length - validCount,
    };
  }, [parsedRows]);

  return (
    <main style={{ maxWidth: 960, margin: '2rem auto', fontFamily: 'system-ui, sans-serif', padding: '0 1rem' }}>
      <h1>SQL Bulk ETL Ingestion &amp; Dead-Letter Monitor</h1>
      <p>Client-side pre-flight CSV validator mirroring <code>AccountRowValidator</code> rules before <code>SqlBulkCopy</code> staging.</p>

      <div style={{ display: 'flex', gap: '1rem', marginBottom: '1rem' }}>
        <div style={{ padding: '0.75rem 1.25rem', background: '#f1f5f9', borderRadius: 6 }}>
          <strong>Total Rows:</strong> {metrics.totalRows}
        </div>
        <div style={{ padding: '0.75rem 1.25rem', background: '#dcfce7', color: '#166534', borderRadius: 6 }}>
          <strong>Ready for MERGE:</strong> {metrics.validCount}
        </div>
        <div style={{ padding: '0.75rem 1.25rem', background: '#fee2e2', color: '#991b1b', borderRadius: 6 }}>
          <strong>Dead-Lettered:</strong> {metrics.deadLetterCount}
        </div>
      </div>

      <textarea
        rows={7}
        value={rawCsv}
        onChange={(e) => setRawCsv(e.target.value)}
        style={{ width: '100%', fontFamily: 'monospace', padding: '0.75rem', marginBottom: '1.5rem' }}
      />

      <table style={{ width: '100%', borderCollapse: 'collapse' }}>
        <thead>
          <tr style={{ borderBottom: '2px solid #cbd5e1', textAlign: 'left' }}>
            <th style={{ padding: '0.5rem' }}>Row</th>
            <th style={{ padding: '0.5rem' }}>Account</th>
            <th style={{ padding: '0.5rem' }}>Company</th>
            <th style={{ padding: '0.5rem' }}>Region</th>
            <th style={{ padding: '0.5rem' }}>Status</th>
          </tr>
        </thead>
        <tbody>
          {parsedRows.map((row) => (
            <tr key={row.rowNumber} style={{ borderBottom: '1px solid #e2e8f0' }}>
              <td style={{ padding: '0.5rem' }}>#{row.rowNumber}</td>
              <td style={{ padding: '0.5rem' }}>{row.accountCode}</td>
              <td style={{ padding: '0.5rem' }}>{row.companyName}</td>
              <td style={{ padding: '0.5rem' }}>{row.regionCode}</td>
              <td style={{ padding: '0.5rem', color: row.isValid ? '#166534' : '#991b1b' }}>
                {row.isValid ? 'Valid (Staged)' : `Dead-Letter: ${row.errors.join(', ')}`}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </main>
  );
}
