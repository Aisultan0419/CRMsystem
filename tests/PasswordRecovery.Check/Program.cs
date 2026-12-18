using CRMsystem.Data;
using CRMsystem.Models;
using CRMsystem.Services;
using CRMsystem.Repositories;
using CRMsystem.ExternalServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.AspNetCore.Identity;
if (args.Contains("--gmail-diagnostics")) { await GmailDiagnostics.Run(); return; }
if (args.Contains("--photo-cleanup-check")) {
    try { await PhotoCleanupChecks.Run(); }
    catch (Exception error) { Console.Error.WriteLine(error); Environment.ExitCode = 1; }
    return;
}
if (args.Contains("--security-check")) {
    try { await SecurityChecks.Run(args.Contains("--without-native")); }
    catch (Exception error) { Console.Error.WriteLine(error); Environment.ExitCode = 1; }
    return;
}
var options = new DbContextOptionsBuilder<CRMsystemDbContext>().UseNpgsql("Host=127.0.0.1;Port=55439;Database=recovery_check;Username=recovery").Options;
await using var db = new CRMsystemDbContext(options);
await db.Database.MigrateAsync();
var company = new Company { Id = Guid.NewGuid(), Name = "Test" };
var user = new User { Id=Guid.NewGuid(), CompanyId=company.Id, Email=$"{Guid.NewGuid()}@example.com", FullName="Test", IsActive=true };
var hasher = new PasswordHasher<User>(); user.PasswordHash=hasher.HashPassword(user,"old");
db.Add(company); db.Add(user); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> { ["PASSWORD_RESET_HMAC_SECRET"]=new string('x',32) }).Build();
var mail = new Mail();
PasswordRecoveryService Service(CRMsystemDbContext context) => new(new(context),mail,hasher,config,NullLogger<PasswordRecoveryService>.Instance);
var service=Service(db);
void Check(bool value,string name) { if(!value) throw new Exception(name); Console.WriteLine("PASS "+name); }
async Task Cooldown() { await db.RecoveryRateBuckets.ExecuteDeleteAsync(); db.ChangeTracker.Clear(); }
Check(await service.RequestAsync(user.Email,"ip",default),"request"); var first=mail.Code;
Check(first.Length==6,"six digits");
Check(!await service.ResetAsync(user.Email,"wrong!","new",default),"wrong code");
for(int i=0;i<4;i++) await service.ResetAsync(user.Email,"wrong!","new",default);
Check(!await service.ResetAsync(user.Email,first,"new",default),"attempt limit");
await Cooldown(); await service.RequestAsync(user.Email,"ip",default); var second=mail.Code;
Check(first!=second,"resend rotates code"); Check(!await service.ResetAsync(user.Email,first,"new",default),"old code rejected");
await db.Users.Where(u=>u.Id==user.Id).ExecuteUpdateAsync(s=>s.SetProperty(u=>u.ResetExpiresAt,DateTime.UtcNow.AddSeconds(-1)));
db.ChangeTracker.Clear(); Check(!await service.ResetAsync(user.Email,second,"new",default),"expiry");
await Cooldown(); await service.RequestAsync(user.Email,"ip",default); var current=mail.Code;
async Task<bool> Redeem() { await using var context=new CRMsystemDbContext(options); return await Service(context).ResetAsync(user.Email,current,"new",default); }
var results=await Task.WhenAll(Redeem(),Redeem()); Check(results.Count(x=>x)==1,"atomic concurrent use");
Check(!await service.ResetAsync(user.Email,current,"new",default),"no reuse");
db.ChangeTracker.Clear(); var changed=await db.Users.SingleAsync(u=>u.Id==user.Id);
Check(changed.SessionVersion==1,"sessions revoked"); Check(hasher.VerifyHashedPassword(changed,changed.PasswordHash,"new")!=PasswordVerificationResult.Failed,"new password works");
Check(hasher.VerifyHashedPassword(changed,changed.PasswordHash,"old")==PasswordVerificationResult.Failed,"old password rejected");
await Cooldown(); mail.Fail=true; Check(await service.RequestAsync(user.Email,"ip",default),"delivery failure private");
db.ChangeTracker.Clear(); Check((await db.Users.SingleAsync(u=>u.Id==user.Id)).ResetHash is null,"failed delivery invalidates code");
Check(await service.RequestAsync("missing@example.com","ip",default),"unknown email same result");
var repo=new PasswordRecoveryRepository(db); var rateKey=Guid.NewGuid().ToString(); Check(await repo.AllowAsync(rateKey,1,0,default),"first rate request"); Check(!await repo.AllowAsync(rateKey,1,0,default),"rate limited");
var googleConfig = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> {
 ["EMAIL_ADDRESS"]="boxlane@example.com", ["GMAIL_CLIENT_ID"]="test", ["GMAIL_CLIENT_SECRET"]="test", ["GMAIL_REFRESH_TOKEN"]="test"
}).Build();
var handler = new GoogleHandler(); var gmail = new GmailEmailSender(new ClientFactory(handler),googleConfig,NullLogger<GmailEmailSender>.Instance);
await gmail.SendAsync("user@example.com","123456",default); await gmail.SendAsync("user@example.com","654321",default);
Check(handler.Tokens==1 && handler.Messages==2,"Gmail access token reused, MIME and base64url valid");
handler.Fail=true;
try { await gmail.SendAsync("user@example.com","123456",default); throw new Exception("expected Google rejection"); }
catch(HttpRequestException) { Console.WriteLine("PASS Google API rejection"); }
Console.WriteLine("ALL PASSED");
class Mail : IRecoveryEmailSender { public string Code=""; public bool Fail; public Task SendAsync(string email,string code,CancellationToken ct) { if(Fail)throw new HttpRequestException(); Code=code;return Task.CompletedTask; } }

class ClientFactory(HttpMessageHandler handler) : IHttpClientFactory
{ public HttpClient CreateClient(string name) => new(handler, false); }
class GoogleHandler : HttpMessageHandler
{
 public int Tokens, Messages; public bool Fail;
 protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
 {
  if(Fail) return new(System.Net.HttpStatusCode.ServiceUnavailable);
  if(request.RequestUri!.Host=="oauth2.googleapis.com") { Tokens++; return new(System.Net.HttpStatusCode.OK) { Content=new StringContent("{\"access_token\":\"test-token\",\"expires_in\":3600}") }; }
  Messages++;
  using var json=System.Text.Json.JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
  var raw=json.RootElement.GetProperty("raw").GetString()!;
  if(raw.Contains('+') || raw.Contains('/') || raw.Contains('=')) throw new Exception("base64url");
  var value=raw.Replace('-','+').Replace('_','/'); value=value.PadRight((value.Length+3)/4*4,'=');
  var mime=System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(value));
  if(!mime.StartsWith("From: Boxlane <boxlane@example.com>\r\n") || !mime.Contains("Content-Type: text/plain; charset=UTF-8")) throw new Exception("MIME");
  if(request.Headers.Authorization?.Parameter!="test-token") throw new Exception("Bearer");
  return new(System.Net.HttpStatusCode.OK) { Content=new StringContent("{}") };
 }
}
