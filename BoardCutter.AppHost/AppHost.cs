var builder = DistributedApplication.CreateBuilder(args);

var boardCutterWeb = builder.AddDotnetProject("BoardCutter-Web", "../BoardCutter.Web/BoardCutter.Web.csproj")
    .WithHttpHealthCheck("/health");

// The app is opened through Vite (http://localhost:5173), which proxies the hubs, /api and
// auth routes to the backend at BACKEND_URL. Fixed port, not proxied: Auth0's allowed callback
// URLs and the bookmarks people use need a stable address.
builder.AddViteApp("BoardCutter-Vite-Dev", "../BoardCutter.Client")
    .WithEndpoint("http", endpoint =>
    {
        endpoint.Port = 5173;
        endpoint.IsProxied = false;
    })
    .WithEnvironment("BACKEND_URL", boardCutterWeb.GetEndpoint("http"))
    .WithExternalHttpEndpoints()
    .WaitFor(boardCutterWeb);

builder.Build().Run();
