using HumanResourceMgt.Data;
using HumanResourceMgt.Hubs;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.Cookies;
using StackExchange.Redis;//redis
using HumanResourceMgt.Helpers.HR.Attendance;



if (args is ["facetest", var official])                  
{
    using var camera = new OpenCvSharp.VideoCapture(0);  
    using var frame = new OpenCvSharp.Mat();             

    for (var i = 0; i < 20; i++) camera.Read(frame);     
    if (frame.Empty())                                   
    {
        Console.WriteLine("Camera not available. Close other apps using it.");
        return;                                         
    }

    OpenCvSharp.Cv2.ImEncode(".jpg", frame, out var live);
    File.WriteAllBytes("live_debug.jpg", live);
    using var helper = new FaceMatchHelper(Path.Combine(AppContext.BaseDirectory, "AiModels")); 
    Console.WriteLine(helper.Compare(File.ReadAllBytes(official), live));                      
    return;                                              
}

if (args is ["tracktest"])          // live preview test
{
    CameraPreviewHelper.RunAll();      // open the camera window
    return;                         // don't start the website
}
var builder = WebApplication.CreateBuilder(args);

// Razor Pages
builder.Services.AddRazorPages();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Login";
        options.AccessDeniedPath = "/Login";
    });
builder.Services.AddSignalR();
builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
{
    var redisOptions = ConfigurationOptions.Parse(
        builder.Configuration.GetConnectionString("Redis")
        ?? throw new InvalidOperationException("Redis connection string is missing!"));

    redisOptions.AbortOnConnectFail = false; 
    redisOptions.AsyncTimeout = 500;    // ms
    redisOptions.SyncTimeout = 500;
    redisOptions.ConnectTimeout = 2000;  
    return ConnectionMultiplexer.Connect(redisOptions);
});
builder.Services.AddSingleton<PresenceService>();
builder.Services.AddHostedService<PresenceSweeper>();
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")));

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseStaticFiles();

app.UseRouting();
app.UseWebSockets();
app.UseAuthentication();
app.UseAuthorization();

app.MapRazorPages();
app.MapHub<ChatHub>("/chathub");

app.Run();
