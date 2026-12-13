using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using QLCafeXML.Models;
namespace QLCafeXML.Services;

public static class UiErrors
{
    public static string Message(Exception ex) => ex switch
    {
        CafeException => ex.Message,
        SqlException { Number: 2601 or 2627 } => "Mã đã tồn tại. Vui lòng chọn mã khác.",
        SqlException { Number: 547 } => "Dữ liệu đang được tham chiếu hoặc khóa ngoại không hợp lệ. Hãy kiểm tra món, loại món, bàn và nhân viên liên quan.",
        SqlException { Number: 1205 } => "Có thao tác đồng thời. Vui lòng tải lại và thử lại.",
        SqlException => "Không thể thực hiện thao tác SQL Server. Kiểm tra database QLCAFE, quyền truy cập và ConnectionStrings:QLCAFE. Chi tiết đã được ghi vào log.",
        System.Xml.XPath.XPathException => "Biểu thức XPath không hợp lệ. Vui lòng kiểm tra cú pháp.",
        System.Xml.XmlException => "XML sai cú pháp hoặc chứa DTD không được phép.",
        System.Xml.Schema.XmlSchemaException => "Lược đồ XSD không hợp lệ. Kiểm tra file Schemas/QLCAFE.xsd.",
        System.Xml.Xsl.XsltException => "Không thể chuyển đổi XSLT. Kiểm tra XML và stylesheet trong thư mục XSLT; chi tiết đã được ghi vào log.",
        IOException or UnauthorizedAccessException => "Không thể đọc hoặc ghi XML. Kiểm tra thư mục XMLData, Schemas, XSLT và quyền truy cập.",
        _ => "Không thể hoàn thành thao tác. Vui lòng thử lại; chi tiết lỗi đã được ghi vào log."
    };
}
public class CafeExceptionFilter(ILogger<CafeExceptionFilter> logger) : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        logger.LogError(context.Exception, "Lỗi tại {Path}", context.HttpContext.Request.Path);
        var result = new ViewResult { ViewName = "~/Views/Shared/Problem.cshtml", StatusCode = context.Exception is CafeException ? 400 : 500 };
        result.ViewData = new Microsoft.AspNetCore.Mvc.ViewFeatures.ViewDataDictionary(new Microsoft.AspNetCore.Mvc.ModelBinding.EmptyModelMetadataProvider(), context.ModelState) { { "Message", UiErrors.Message(context.Exception) } };
        context.Result = result;
        context.ExceptionHandled = true;
    }
}
