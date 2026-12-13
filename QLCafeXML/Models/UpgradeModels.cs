using System.Data;

namespace QLCafeXML.Models;

public record AccountIdentity(string User, string Role, string Stamp, string? Employee);
public record SyncChange(string Entity, string Key, string Operation, string Description);
public record SyncPreview(string XmlVersion, string SqlVersion, bool Replace, List<SyncChange> Changes);
public record XmlBackup(string Name, DateTime CreatedAt, long Size);
public record TableServiceView(DataTable Tables, DataTable Invoices, DataTable Employees);
public record ReceiptView(DataSet Data, string InvoiceId, string Html);
