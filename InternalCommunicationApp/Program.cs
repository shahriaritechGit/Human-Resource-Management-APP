using InternalCommunicationApp.Data;
using InternalCommunicationApp.Hubs;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.Cookies;
using StackExchange.Redis;
using InternalCommunicationApp.Helpers.HR.Attendance;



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

//if (args is ["tracktest"])                              // test with the laptop camera
//{
//    using var camera = new OpenCvSharp.VideoCapture(0); // open the webcam
//    using var frame = new OpenCvSharp.Mat();            // reused for every frame to save RAM
//    using var helper = new FaceMatchHelper(Path.Combine(AppContext.BaseDirectory, "AiModels"));
//    var tracker = new FaceTrackHelper();                // remembers who is who
//    var top = new OpenCvSharp.Point2f(0.5f, 0f);       // test line: top middle
//    var bottom = new OpenCvSharp.Point2f(0.5f, 1f);    // test line: bottom middle
//    InternalCommunicationApp.Models.HR.Attendance.DoorRuleModel[] rules =
//    {
//        new(top, bottom, true, TimeOnly.MinValue, TimeOnly.MaxValue, "IN"),   // one direction, all day
//        new(top, bottom, false, TimeOnly.MinValue, TimeOnly.MaxValue, "OUT")  // other direction, all day
//    };

//    for (var n = 0; n < 300; n++)                       // process 300 frames, then stop
//    {
//        if (!camera.Read(frame) || frame.Empty()) continue;      // skip bad frames
//        var tracks = tracker.Update(helper.DetectBoxes(frame));  // detect, then track
//        foreach (var t in tracks)                          // check every visible person
//        {
//            var action = DoorCrossHelper.Check(t, frame.Size(), rules, TimeOnly.FromDateTime(DateTime.Now));
//            if (action is not null) Console.WriteLine($"ID {t.Id}: {action}"); // report the crossing
//        }
//        if (n % 15 == 0)                                         // print only occasionally
//            Console.WriteLine(string.Join(" | ", tracks.Select(t => $"ID {t.Id} at x={t.Box.X}")));
//    }
//    return;                                             // don't start the website
//}
if (args is ["tracktest"])          // live preview test
{
    CameraPreviewHelper.Run();      // open the camera window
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
