using System.Globalization;
using System.Xml;
using System.Xml.XPath;
using QLCafeXML.Models;

namespace QLCafeXML.Services;

public static class XmlXPathService
{
    public static List<string> Execute(string content, string expression)
    {
        if (string.IsNullOrWhiteSpace(expression) || expression.Length > 1000)
            throw new CafeException("XPath phải có từ 1 đến 1000 ký tự.");
        var document = new XmlDocument { XmlResolver = null };
        using var reader = XmlReader.Create(new StringReader(content), XmlCafeService.SafeReader());
        document.Load(reader);
        var result = document.CreateNavigator()!.Evaluate(expression);
        if (result is not XPathNodeIterator nodes)
            return [Convert.ToString(result, CultureInfo.InvariantCulture) ?? ""];
        var values = new List<string>();
        while (nodes.MoveNext() && values.Count < 200)
            values.Add(nodes.Current!.OuterXml);
        return values;
    }
}
