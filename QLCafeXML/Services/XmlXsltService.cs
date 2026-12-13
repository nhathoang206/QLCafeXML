using System.Xml;
using System.Xml.Xsl;

namespace QLCafeXML.Services;

public static class XmlXsltService
{
    public static string Transform(string content, string stylesheetPath, string data)
    {
        var transform = new XslCompiledTransform();
        using (var stylesheet = XmlReader.Create(stylesheetPath, XmlCafeService.SafeReader()))
            transform.Load(stylesheet, new XsltSettings(enableDocumentFunction: false, enableScript: false), null);
        var parameters = new XsltArgumentList();
        parameters.AddParam("Data", "", data);
        using var output = new Utf8StringWriter();
        using var source = XmlReader.Create(new StringReader(content), XmlCafeService.SafeReader());
        using (var writer = XmlWriter.Create(output, transform.OutputSettings))
            transform.Transform(source, parameters, writer);
        return output.ToString();
    }
}
