using System.Data;
using System.Xml;
using System.Xml.Schema;
using QLCafeXML.Models;

namespace QLCafeXML.Services;

public static class XmlSchemaValidator
{
    public static List<string> Validate(string content, string schemaPath, Func<string, DataSet> readDataSet)
    {
        var errors = new List<string>();
        try
        {
            var settings = XmlCafeService.SafeReader();
            settings.ValidationType = ValidationType.Schema;
            settings.Schemas.XmlResolver = null;
            using (var schema = XmlReader.Create(schemaPath, XmlCafeService.SafeReader()))
                settings.Schemas.Add(null, schema);
            settings.ValidationFlags = XmlSchemaValidationFlags.ProcessIdentityConstraints | XmlSchemaValidationFlags.ReportValidationWarnings;
            settings.ValidationEventHandler += (_, e) =>
            {
                if (errors.Count < 50)
                    errors.Add($"Lỗi XSD dòng {e.Exception.LineNumber}: {e.Message}");
            };
            using var reader = XmlReader.Create(new StringReader(content), settings);
            while (reader.Read())
            {
            }
            if (errors.Count == 0)
                CafeIntegrity.Ensure(readDataSet(content));
        }
        catch (XmlException ex) { errors.Add($"XML sai cú pháp tại dòng {ex.LineNumber}, cột {ex.LinePosition}: {ex.Message}"); }
        catch (XmlSchemaException ex) { errors.Add($"Lỗi lược đồ XSD: {ex.Message}"); }
        catch (Exception ex) when (ex is CafeException or ConstraintException or FormatException or InvalidCastException or OverflowException)
        {
            errors.Add("Dữ liệu XML không hợp lệ: " + ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            errors.Add("Không thể đọc lược đồ XSD. Kiểm tra Schemas/QLCAFE.xsd và quyền truy cập.");
        }
        return errors;
    }
}
