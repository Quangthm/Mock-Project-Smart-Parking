using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.IdentityModel.Tokens;
using SmartParking.IoTService.API;
using SmartParking.IoTService.API.Authentication;
using SmartParking.IoTService.Application.Assistant.Chat;
using SmartParking.IoTService.Application.Assistant.Guest;
using SmartParking.IoTService.Application.Assistant.Knowledge;
using SmartParking.IoTService.Application.Assistant.Management;
using SmartParking.IoTService.Infrastructure.Assistant.Guest;

namespace SmartParking.IoTService.Tests;

internal sealed class AuthenticatedChatFixture : IAsyncDisposable
{
    public Guid Account=Guid.NewGuid(),User=Guid.NewGuid();public AuthenticatedChatClock Clock=new();public ChatMemoryStore Store;
    public GuestFaqTests.Store Settings=new();public AuthenticatedChatCorpus Corpus=new();public ChatAnswers Answers=new();
    public HttpClient Client=null!;private WebApplication app=null!;private RSA key=RSA.Create(2048);private string initial="";
    public Meter Meter => app.Services.GetRequiredService<IMeterFactory>().Create("SmartPark.Assistant");
    private AuthenticatedChatFixture(){Store=new(Clock);}
    public static async Task<AuthenticatedChatFixture> Create(int generation=20000, int overall=25000, AuthenticatedChatReadOwner? owner=null,
        bool search=false, bool measure=false, IChatStore? chatStore=null, IHttpClientFactory? providerTransport=null, bool publicFaq=false)
    {
        var f=new AuthenticatedChatFixture();var fallback=new FakeGuestAnswerFactory();
        var generator=new ManagedDemoGenerator(f.Settings,new GuestFaqTests.Protector(),fallback,f.Clock,NullLogger<ManagedDemoGenerator>.Instance);
        f.app=AssistantGuestHost.Build(["--environment","Production"],b=>
        {
            b.Configuration.Sources.Clear();b.WebHost.UseTestServer();b.Services.AddSingleton<TimeProvider>(f.Clock);
            if (measure || publicFaq) b.Services.AddSingleton(new GuestOptions(true));
            if (measure)
            {
                b.Logging.ClearProviders();
                if (providerTransport is null) b.Services.AddSingleton<IGuestAnswerFactory, GuestAnswerFactory>();
                else b.Services.AddSingleton<IGuestAnswerFactory>(new GuestAnswerFactory(providerTransport));
            }
            if (owner is not null)
            {
                b.Configuration.AddInMemoryCollection(new Dictionary<string,string?> {
                    ["Assistant:Reads:Search:MaxAgeSeconds"]="60", ["Assistant:Reads:Search:ClockSkewSeconds"]="5", ["Assistant:Reads:Search:Enabled"]=search.ToString(), ["Assistant:Reads:Search:Origin"]="https://synthetic-search.invalid",
                    ["Assistant:Reads:User:Enabled"]="true", ["Assistant:Reads:User:Origin"]="https://synthetic-user.invalid",
                    ["Assistant:Reads:Operations:Enabled"]="true", ["Assistant:Reads:Operations:Origin"]="https://synthetic-operations.invalid" });
                foreach (var name in new[] { "assistant-user-read", "assistant-operations-read", "assistant-parking-search" })
                    b.Services.PostConfigure<Microsoft.Extensions.Http.HttpClientFactoryOptions>(name, o => o.HttpMessageHandlerBuilderActions.Add(h => h.PrimaryHandler=owner));
            }
            b.Services.AddAssistantAuthentication("synthetic-user","synthetic-assistant",f.key.ExportSubjectPublicKeyInfoPem(),f.Clock);
            b.Services.AddAuthorization(o=>o.AddPolicy("AssistantAdmin",p=>p.RequireAuthenticatedUser().RequireRole("admin")));
            b.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
            b.Services.AddSingleton<IChatStore>(chatStore ?? f.Store);b.Services.AddSingleton<IAssistantManagementStore>(f.Settings);b.Services.AddSingleton<IPublicKnowledge>(f.Corpus);
            if (!measure) b.Services.AddSingleton<IGuestAnswerFactory>(f.Answers);
            b.Services.AddSingleton(generator);b.Services.AddSingleton(new ChatOptions(true,generation,overall));
        });
        await f.app.StartAsync();f.Client=f.app.GetTestClient();f.initial=f.Token();return f;
    }
    public void EnableProvider() => Settings.State=Settings.State with {Providers=[new("openai","synthetic-model",true,1)],Keys=[new(Guid.NewGuid(),"openai","synthetic",true,1,Guid.NewGuid(),Clock.Now,null)]};
    public string Token(Guid? account=null,Guid? user=null,string role="driver",bool expired=false)
    {
        var header=Base64UrlEncoder.Encode("{\"alg\":\"RS256\",\"typ\":\"JWT\"}");var payload=JsonSerializer.Serialize(new{iss="synthetic-user",aud="synthetic-assistant",sub=(user??User).ToString(),account_id=(account??Account).ToString(),jti=Guid.NewGuid().ToString("N"),role,nbf=Clock.Now.AddSeconds(-1).ToUnixTimeSeconds(),exp=Clock.Now.AddSeconds(expired?0:2).ToUnixTimeSeconds()});
        var unsigned=header+"."+Base64UrlEncoder.Encode(payload);return unsigned+"."+Base64UrlEncoder.Encode(key.SignData(Encoding.ASCII.GetBytes(unsigned),HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1));
    }
    public Task<HttpResponseMessage> Get(string path,string? token=null)=>Send(HttpMethod.Get,path,null,token);
    public Task<HttpResponseMessage> Post(string path,object body,string? token=null)=>Send(HttpMethod.Post,path,body,token);
    private Task<HttpResponseMessage> Send(HttpMethod method,string path,object? body,string? token)
    {var request=new HttpRequestMessage(method,path);if(body is not null)request.Content=JsonContent.Create(body);if(token!="")request.Headers.Authorization=new("Bearer",token??initial);return Client.SendAsync(request);}
    public async Task<JsonElement> Data(HttpResponseMessage response){Assert.True(response.IsSuccessStatusCode,await response.Content.ReadAsStringAsync());Assert.Equal("no-store",response.Headers.CacheControl?.ToString());return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").Clone();}
    public async Task<Guid> Conversation(Guid? creation=null,string? token=null)=> (await Data(await Post("/api/assistant/conversations",new{clientConversationId=creation??Guid.NewGuid(),locale="en",accountId=Guid.NewGuid()},token))).GetProperty("id").GetGuid();
    public async ValueTask DisposeAsync(){Answers.Release.TrySetResult();Client.Dispose();await app.StopAsync();await app.DisposeAsync();key.Dispose();}
}
