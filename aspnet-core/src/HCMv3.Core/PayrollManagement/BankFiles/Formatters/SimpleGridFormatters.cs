using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace HCMv3.PayrollManagement.BankFiles.Formatters;

/// <summary>
/// KIB-G1 -- Grid, all clients. Ported from <c>uscBankFile2.ascx.cs:1798-1852</c>.
/// Ordered by employee id.
/// </summary>
public class KibG1Formatter : IBankFileFormatter
{
    public string FormatCode => BankFileFormatCodes.KibG1;

    public string PayerBankCode => "KIB";

    internal const string EmployeeIban = "IBAN";
    internal const string EmployeeName = "Name";
    internal const string EmployeeCivilId = "Civil ID";
    internal const string SalaryAmount = "Salary Amount";

    public BankFileDocument Build(BankFileContext context)
    {
        var doc = new BankFileDocument
        {
            Kind = BankFileDocumentKind.Grid,
            FormatCode = FormatCode,
            Columns = new List<string> { EmployeeIban, EmployeeName, EmployeeCivilId, SalaryAmount }
        };

        foreach (var row in context.Rows.OrderBy(r => r.EmployeeId))
        {
            doc.Rows.Add(new List<object>
            {
                row.HasBankRecord ? row.Iban : null,
                row.FullNameEn,
                row.CivilId.ToString(),
                row.Amount
            });
        }

        return doc;
    }
}

/// <summary>
/// WRB-G1 -- Grid, all clients. Ported from <c>uscBankFile2.ascx.cs:1864-1917</c>.
/// Same data as KIB-G1 but Civil ID leads and the IBAN sits third.
/// </summary>
public class WrbG1Formatter : IBankFileFormatter
{
    public string FormatCode => BankFileFormatCodes.WrbG1;

    public string PayerBankCode => "WRB";

    internal const string EmployeeCivilId = "Civil ID";
    internal const string EmployeeName = "Name";
    internal const string EmployeeIban = "IBAN";
    internal const string SalaryAmount = "Salary Amount";

    public BankFileDocument Build(BankFileContext context)
    {
        var doc = new BankFileDocument
        {
            Kind = BankFileDocumentKind.Grid,
            FormatCode = FormatCode,
            Columns = new List<string> { EmployeeCivilId, EmployeeName, EmployeeIban, SalaryAmount }
        };

        foreach (var row in context.Rows.OrderBy(r => r.EmployeeId))
        {
            doc.Rows.Add(new List<object>
            {
                row.CivilId.ToString(),
                row.FullNameEn,
                row.HasBankRecord ? row.Iban : null,
                row.Amount
            });
        }

        return doc;
    }
}

/// <summary>
/// NBR-G1 -- Grid, all clients. Ported from <c>uscBankFile2.ascx.cs:2318-2375</c>.
/// The legacy <c>formatList</c> test is commented out, so NBR always uses this single layout.
/// </summary>
public class NbrG1Formatter : IBankFileFormatter
{
    public string FormatCode => BankFileFormatCodes.NbrG1;

    public string PayerBankCode => "NBR";

    internal const string Prn = "PRN.";
    internal const string EmployeeName = "EMPLOYEE NAME";
    internal const string CivilIdNo = "CIVIL ID NO.";
    internal const string AccountNo = "ACCOUNT NO.";
    internal const string IbanCode = "IBAN CODE";
    internal const string BankName = "BANK NAME";
    internal const string BranchName = "BRANCH NAME";
    internal const string Amount = "AMOUNT";
    internal const string SwiftCode = "SWIFT CODE";

    public BankFileDocument Build(BankFileContext context)
    {
        var doc = new BankFileDocument
        {
            Kind = BankFileDocumentKind.Grid,
            FormatCode = FormatCode,
            Columns = new List<string>
            {
                Prn, EmployeeName, CivilIdNo, AccountNo, IbanCode, BankName, BranchName, Amount, SwiftCode
            }
        };

        foreach (var row in context.Rows)
        {
            doc.Rows.Add(new List<object>
            {
                row.EmployeeCode,
                row.FullNameEn,
                row.CivilId.ToString(),
                row.HasBankRecord ? row.AccountNum : null,
                row.HasBankRecord ? row.Iban : null,
                row.HasBankRecord ? (row.EmployeeBankCode != null ? row.EmployeeBankNameEn : string.Empty) : null,
                row.HasBankRecord ? row.BankBranch : null,
                row.Amount,
                row.HasBankRecord ? (row.EmployeeBankCode != null ? row.EmployeeBankSwiftCode : string.Empty) : null
            });
        }

        return doc;
    }
}

/// <summary>
/// KFH-G1 -- Grid, all clients. Ported from <c>uscBankFile2.ascx.cs:2387-2439</c>.
/// The Account column falls back to the IBAN when <c>AccountNum</c> is empty (legacy <c>:2423</c>).
/// The "Section" column is declared but never populated by legacy -- kept for layout fidelity.
/// </summary>
public class KfhG1Formatter : IBankFileFormatter
{
    public string FormatCode => BankFileFormatCodes.KfhG1;

    public string PayerBankCode => "KFH";

    internal const string SrNo = "No.";
    internal const string CivilId = "Civil ID";
    internal const string Name = "Name";
    internal const string AccountNo = "Account No.";
    internal const string Amount = "Amount";
    internal const string BankName = "Bank";
    internal const string Section = "Section";

    public BankFileDocument Build(BankFileContext context)
    {
        var doc = new BankFileDocument
        {
            Kind = BankFileDocumentKind.Grid,
            FormatCode = FormatCode,
            Columns = new List<string> { SrNo, CivilId, Name, AccountNo, Amount, BankName, Section }
        };

        foreach (var row in context.Rows)
        {
            object accountNo = null;
            object bankName = null;

            if (row.HasBankRecord)
            {
                accountNo = string.IsNullOrEmpty(row.AccountNum) ? row.Iban : row.AccountNum;
                bankName = row.EmployeeBankCode != null ? row.EmployeeBankNameEn : string.Empty;
            }

            doc.Rows.Add(new List<object>
            {
                // Legacy :2412 writes an int into a string column -> "1", "2", ...
                (doc.Rows.Count + 1).ToString(),
                row.CivilId.ToString(),
                row.FullNameEn,
                accountNo,
                row.Amount,
                bankName,
                null
            });
        }

        return doc;
    }
}

/// <summary>
/// BB-G1 (Boubyan) -- Grid, all clients. Ported from <c>uscBankFile2.ascx.cs:2451-2488</c>.
/// The legacy <c>formatList</c> test is commented out, so BB always uses this single layout.
/// </summary>
public class BbG1Formatter : IBankFileFormatter
{
    public string FormatCode => BankFileFormatCodes.BbG1;

    public string PayerBankCode => "BB";

    internal const string BeneficiaryAccountIban = "Beneficiary Account IBAN";
    internal const string BeneficiaryName = "Beneficiary Name";
    internal const string PaymentAmount = "Payment Amount";

    public BankFileDocument Build(BankFileContext context)
    {
        var doc = new BankFileDocument
        {
            Kind = BankFileDocumentKind.Grid,
            FormatCode = FormatCode,
            Columns = new List<string> { BeneficiaryAccountIban, BeneficiaryName, PaymentAmount }
        };

        foreach (var row in context.Rows)
        {
            doc.Rows.Add(new List<object>
            {
                row.HasBankRecord ? row.Iban : null,
                row.FullNameEn,
                row.Amount
            });
        }

        return doc;
    }
}

/// <summary>
/// BB-G2 -- Boubyan's WPS layout: civil ID, bank, IBAN, net and basic salary, then every allowance and deduction
/// in numbered pairs. Ported from the live <c>uscBankFile.ascx.cs:2509-2575</c>.
///
/// <para>A wage type keeps the SAME pair number for every employee in the file, so the pairs are numbered from
/// all the wage types found in it, in code order. There are always at least five pairs.</para>
/// </summary>
public class BbG2Formatter : IBankFileFormatter
{
    private const int MinimumPairs = 5;
    private const int FixedColumns = 7;
    private const int CellsPerPair = 4;

    public string FormatCode => BankFileFormatCodes.BbG2;

    public string PayerBankCode => "BB";

    public BankFileDocument Build(BankFileContext context)
    {
        var rows = context.Rows.Where(r => r.HasQualifyingNetPay).ToList();
        var allowances = CodesOf(rows, deductions: false);
        var deductions = CodesOf(rows, deductions: true);
        var pairs = Math.Max(MinimumPairs, Math.Max(allowances.Count, deductions.Count));

        var doc = new BankFileDocument
        {
            Kind = BankFileDocumentKind.Grid,
            FormatCode = FormatCode,
            Columns = new List<string>
            {
                "Employee Civil ID", "Employee Name", "Employee Bank BIC", "Employee IBAN",
                "Salary Frequency", "Net Salary", "Basic Salary"
            }
        };

        for (var i = 1; i <= pairs; i++)
        {
            doc.Columns.Add("Allowances " + i + " Description");
            doc.Columns.Add("Allowances " + i + " Value");
            doc.Columns.Add("Deductions " + i + " Description");
            doc.Columns.Add("Deductions " + i + " Value");
        }

        foreach (var row in rows)
        {
            var cells = new List<object>(new object[doc.Columns.Count])
            {
                [0] = row.CivilId.ToString(CultureInfo.InvariantCulture),
                [1] = row.FullNameEn,
                [2] = row.HasBankRecord ? row.EmployeeBankSwiftCode ?? string.Empty : null,
                [3] = row.HasBankRecord ? row.Iban : null,
                [4] = "MONTHLY",
                [5] = row.Amount,
                [6] = row.BasicSalary
            };

            foreach (var wage in row.Wages)
            {
                var pair = (wage.IsDeduction ? deductions : allowances).IndexOf(wage.Code);
                var cell = FixedColumns + pair * CellsPerPair + (wage.IsDeduction ? 2 : 0);
                cells[cell] = wage.NameEn;
                cells[cell + 1] = wage.Amount;
            }

            doc.Rows.Add(cells);
        }

        doc.RecordCount = rows.Count;
        doc.TotalAmount = rows.Sum(r => r.Amount);

        return doc;
    }

    private static List<string> CodesOf(IEnumerable<BankFilePayeeRow> rows, bool deductions) =>
        rows.SelectMany(r => r.Wages)
            .Where(w => w.IsDeduction == deductions)
            .Select(w => w.Code)
            .Distinct()
            .OrderBy(c => c, StringComparer.Ordinal)
            .ToList();
}
