using System.Collections;
using System.Reflection;

if(args.Length!=2)throw new ArgumentException("Cần đường dẫn ScriptDom.dll của SSMS và tệp SQL.");
var assembly=Assembly.LoadFrom(Path.GetFullPath(args[0]));
var type=assembly.GetType("Microsoft.SqlServer.TransactSql.ScriptDom.TSql170Parser")
    ??assembly.GetType("Microsoft.SqlServer.TransactSql.ScriptDom.TSql160Parser")!;
var parser=Activator.CreateInstance(type,new object[]{true})!;
var parse=type.GetMethods().Single(method=>method.Name=="Parse"&&method.GetParameters().Length==2&&method.GetParameters()[0].ParameterType==typeof(TextReader));
object?[] input=[new StringReader(File.ReadAllText(args[1])),null];
parse.Invoke(parser,input);
var errors=(IList)input[1]!;
foreach(var error in errors)
{
    var errorType=error!.GetType();
    Console.WriteLine($"SQL ERROR line {errorType.GetProperty("Line")!.GetValue(error)}: {errorType.GetProperty("Message")!.GetValue(error)}");
}
Console.WriteLine($"SQL SYNTAX: {errors.Count} errors (ScriptDom)");
Environment.ExitCode=errors.Count==0?0:1;
