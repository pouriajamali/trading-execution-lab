using System.Diagnostics;
using System.Net;
using System.Net.ServerSentEvents;
using System.Text.Json;
using System.Reflection;
using System.Collections.Concurrent;

// Only the strategy worker can block. The parent owns a separate control path
// and hosts the mock venue on a random loopback port. No trading credentials.
if (args is ["worker", var address, var scenario])
{
    var endpoint = new Uri(address);
    if (endpoint.Host != "127.0.0.1" || endpoint.Scheme != "http") return;
    using var workerClient = new HttpClient(new HttpClientHandler { UseProxy=false, AllowAutoRedirect=false }) {BaseAddress=endpoint};
    if (scenario != "normal")
    {
        Console.WriteLine("BLOCKED");
        await Task.Delay(Timeout.Infinite); // deliberate stalled loop, terminated by the parent
        return;
    }
    Console.WriteLine("READY");
    if (await Console.In.ReadLineAsync()=="cancel")
    {
        using var response=await workerClient.PostAsync($"/cancel/{scenario}",null);
        Console.WriteLine((int)response.StatusCode);
    }
    return;
}
var builder=WebApplication.CreateSlimBuilder();
builder.Logging.ClearProviders();
builder.WebHost.ConfigureKestrel(o=>o.Listen(IPAddress.Loopback,0));
await using var server=builder.Build();
var received=new ConcurrentDictionary<string,int>();
server.MapPost("/cancel/{id}", (string id) =>
{
    if(id=="unreachable") return Results.StatusCode(503);
    received.AddOrUpdate(id,1,(_,v)=>v+1);
    return Results.Accepted();
});
server.MapGet("/events/{id}",(string id)=>TypedResults.ServerSentEvents(Events(id),"order"));
async IAsyncEnumerable<string> Events(string id)
{
    await Task.Yield();
    if (!received.ContainsKey(id)) yield break;
    yield return "received";
    if (id=="normal") {yield return "cancelled 7";yield break;}
    yield return "fill 2";
    if (id!="lost-ack") yield return "cancelled 5";
}
await server.StartAsync();
try
{
    string host=server.Urls.Single();
    using var control=new HttpClient(new HttpClientHandler{UseProxy=false}){BaseAddress=new Uri(host),Timeout=TimeSpan.FromSeconds(10)};
    List<object> runs=[];
    foreach (var (id,expectedStatus,expectedFilled,expectedCancelled,expectedHeld) in new[]{
        ("normal",202,3,7,0), ("blocked",0,3,0,7), ("supervisor",202,5,5,0),
        ("lost-ack",202,5,0,5), ("unreachable",503,3,0,7)})
    {
        var start=new ProcessStartInfo("dotnet"){UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,CreateNoWindow=true};
        foreach(var arg in new[]{Assembly.GetExecutingAssembly().Location,"worker",host,id})start.ArgumentList.Add(arg);
        using var worker=Process.Start(start)!;
        using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var ct=deadline.Token;
        try
        {
            string? state=await worker.StandardOutput.ReadLineAsync(ct);
            if(state!=(id=="normal"?"READY":"BLOCKED")) throw new Exception("Worker failed to initialize");
            var clock=Stopwatch.StartNew();
            List<object> trace=[];
            void Log(string e)=>trace.Add(new {elapsedMs=Math.Round(clock.Elapsed.TotalMilliseconds,3),description=e});
            Log("10 ordered, 3 filled. Worker "+state);
            int status=0;
            if(id=="normal"||id=="blocked")
            {
                Log("Request via worker");
                await worker.StandardInput.WriteLineAsync("cancel");
                await worker.StandardInput.FlushAsync();
                if(id=="normal")status=int.Parse((await worker.StandardOutput.ReadLineAsync(ct))!);
                else
                {
                    await Task.Delay(150,ct);
                    if(worker.HasExited)throw new Exception("Unexpected worker exit");
                    Log("Worker still blocked at observation cutoff");
                }
            }
            else
            {
                Log("Direct request from separate supervisor");
                using var response=await control.PostAsync("/cancel/"+id,null,ct);
                status=(int)response.StatusCode;
            }
            int filled=3,cancelled=0,held=7;
            Log(status==0?"No reply":"HTTP "+status);
            using var stream=await control.GetStreamAsync("/events/"+id,ct);
            var observations=new List<string>();
            await foreach(var ev in SseParser.Create(stream).EnumerateAsync(ct))
            {
                if(ev.EventType!="order")throw new Exception("Bad event type");
                string msg=ev.Data;
                observations.Add(msg);
                Log(msg);
                switch(msg)
                {
                    case "received":break;
                    case "fill 2": filled+=2;held-=2;break;
                    case "cancelled 7" or "cancelled 5":
                        cancelled=int.Parse(msg.Split(' ')[1]);
                        if(cancelled!=held)throw new Exception("Wrong confirmation");
                        held=0;break;
                    default:throw new Exception("Unrecognized message");
                }
                if(filled+held+cancelled!=10 || held<0) throw new Exception("Broken conservation");
            }
            var expectedEvents=id switch {"normal"=>"received,cancelled 7","supervisor"=>"received,fill 2,cancelled 5","lost-ack"=>"received,fill 2",_=>""};
            var count=received.GetValueOrDefault(id);
            if((status,filled,cancelled,held)!=(expectedStatus,expectedFilled,expectedCancelled,expectedHeld)
                ||count!=(status==202?1:0)||string.Join(',',observations)!=expectedEvents)throw new Exception(id);
            var decision=held==0?"CANCEL CONFIRMED":"HOLD AND RECONCILE";
            runs.Add(new{id,worker=state,status,received=count,filled,cancelled,held,decision,observations,trace});
            Console.WriteLine($"{id,-14} HTTP {status,3} | {filled} filled | {cancelled} cancelled | {held} reserved | {decision}");
        }
        finally
        {
            if(!worker.HasExited)worker.Kill();
            await worker.WaitForExitAsync();
        }
    }
    File.WriteAllText("trading.json",JsonSerializer.Serialize(new{runtime=Environment.Version.ToString(),scope="loopback simulation",runs},new JsonSerializerOptions{WriteIndented=true}));
    Console.WriteLine("PASS 5/5. Times record client observations, not exchange latency.");
}
finally { await server.StopAsync(); }
