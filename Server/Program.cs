using GameServer;

Console.WriteLine("========================================");
Console.WriteLine("  2D Multiplayer Game Server");
Console.WriteLine($"  Port: {Constants.PORT}");
Console.WriteLine($"  Max Players: {Constants.MAX_PLAYERS}");
Console.WriteLine($"  Sync Interval: {Constants.SYNC_INTERVAL_MS}ms");
Console.WriteLine("========================================");

var server = new NetworkServer();
server.Start();

Console.WriteLine("\nPress any key to shut down the server...");
Console.ReadKey();
server.Stop();
