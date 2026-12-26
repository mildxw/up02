#if LOCAL_TEST
using Microsoft.AspNetCore.Http.Features;
using System.Text.Json;
using System.Text.Json.Nodes;
class EndpointTest : IHttpRequestBodyDetectionFeature
{
    public bool CanHaveBody=>true;
    public static async Task Run(WebApplication app){
        var endpoints=((IEndpointRouteBuilder)app).DataSources.SelectMany(d=>d.Endpoints).OfType<RouteEndpoint>().ToList();
        Console.InputEncoding=Console.OutputEncoding=new System.Text.UTF8Encoding(false);
        while(Console.ReadLine() is string line){
            var obj=JsonNode.Parse(line);
            var action=obj["action"].ToString();
            using var scope=app.Services.CreateScope();
            var ctx=new DefaultHttpContext{RequestServices=scope.ServiceProvider};
            ctx.Request.Method=action=="market"?"GET":"POST";
            ctx.Request.Headers.Authorization="Bearer "+obj["token"];
            ctx.Request.RouteValues["action"]=action;
            ctx.Request.ContentType="application/json";
            ctx.Request.Body=new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(obj["body"]));
            ctx.Features.Set<IHttpRequestBodyDetectionFeature>(new EndpointTest());
            var output=new MemoryStream();ctx.Response.Body=output;
            await endpoints.Single(e=>e.RoutePattern.RawText==(action=="market"?"/market":"/{action}")).RequestDelegate(ctx);
            Console.WriteLine("RESULT "+ctx.Response.StatusCode+" "+Convert.ToBase64String(output.ToArray()));
        }
    }
}
#endif
