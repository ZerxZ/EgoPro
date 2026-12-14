using EgoPro.Backend.CardAuthoring;

if (args.Length != 2)
{
    Console.Error.WriteLine("用法  dotnet run --project backend/EgoPro.CardForge -- <卡片定义目录> <全新输出目录>");
    return 2;
}
try
{
    int count = CardPackCompiler.Build(args[0], args[1]);
    Console.WriteLine($"已生成 {count} 张 DIY 卡，输出目录 {Path.GetFullPath(args[1])}");
    return 0;
}
catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException
    or ArgumentException or Microsoft.Data.Sqlite.SqliteException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
