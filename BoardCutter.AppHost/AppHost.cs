var builder = DistributedApplication.CreateBuilder(args);

var boardCutterWeb = builder.AddProject<Projects.BoardCutter_Web>("BoardCutter-Web")
    .WithHttpHealthCheck("/health");

// The app is opened through Vite (http://localhost:5173), which proxies the hubs, /api and
// auth routes to the backend at BACKEND_URL.
builder.AddNpmApp("BoardCutter-Vite-Dev", "../BoardCutter.Client", "dev")
    .WithEnvironment("BACKEND_URL", boardCutterWeb.GetEndpoint("http"))
    .WithHttpEndpoint(port: 5173, isProxied: false)
    .WithExternalHttpEndpoints()
    .WaitFor(boardCutterWeb);

builder.Build().Run();
