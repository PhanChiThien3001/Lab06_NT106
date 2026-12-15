using Inventory.Contracts;

// Giai đoạn hiện tại là nền tảng thiết kế + database. TCP listener và nghiệp vụ
// Server chưa được triển khai; chương trình này chỉ xác nhận project khởi động được.
if (args.Contains("--help", StringComparer.OrdinalIgnoreCase) ||
    args.Contains("-h", StringComparer.OrdinalIgnoreCase))
{
    Console.WriteLine("Inventory.Server — Lab 6 Đề A");
    Console.WriteLine("Usage: dotnet run --project src/Inventory.Server");
    Console.WriteLine("Current status: design/database skeleton; TCP server is not implemented yet.");
    return 0;
}

Console.WriteLine($"Inventory.Server (design skeleton) — protocol v{ProtocolConstants.ProtocolVersion}, default port {ProtocolConstants.DefaultPort}");
Console.WriteLine($"Frame limit: {ProtocolConstants.MaxFrameBytes} bytes; header: {ProtocolConstants.FrameHeaderBytes} bytes.");
Console.WriteLine("WARNING: This build does not listen on TCP yet and cannot process inventory operations.");
Console.WriteLine("See docs/AI_HANDOFF_MEMBER1.md for remaining server implementation tasks.");
return 0;
