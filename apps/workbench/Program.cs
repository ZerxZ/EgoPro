using System.Text;
using EgoPro.Workbench;

Console.OutputEncoding = new UTF8Encoding(false);
return WorkbenchCommand.Run(args, Console.Out, Console.Error);
