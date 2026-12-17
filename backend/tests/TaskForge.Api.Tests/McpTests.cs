using System.Net;
using System.Text.Json.Nodes;

namespace TaskForge.Api.Tests;

/// <summary>POST /mcp JSON-RPC 2.0 endpoint testleri (initialize, tools/list, tools/call).</summary>
public sealed class McpTests : ApiTestBase
{
    private async Task<JsonNode> RpcAsync(string token, object body)
    {
        var response = await SendAsync(HttpMethod.Post, "/mcp", token, body);
        response.EnsureSuccessStatusCode();

        var node = JsonNode.Parse(await response.Content.ReadAsStringAsync());
        Assert.NotNull(node);
        return node!;
    }

    [Fact]
    public async Task Initialize_ReturnsServerInfo()
    {
        var (token, _) = await RegisterAsync("mcp-init@taskforge.dev");
        var result = await RpcAsync(token, new { jsonrpc = "2.0", id = 1, method = "initialize" });

        Assert.Equal("2.0", result["jsonrpc"]!.GetValue<string>());
        Assert.Equal("taskforge-mcp", result["result"]!["serverInfo"]!["name"]!.GetValue<string>());
        Assert.NotNull(result["result"]!["protocolVersion"]);
    }

    [Fact]
    public async Task ToolsList_ContainsAllTools()
    {
        var (token, _) = await RegisterAsync("mcp-list@taskforge.dev");
        var result = await RpcAsync(token, new { jsonrpc = "2.0", id = 1, method = "tools/list" });

        var names = result["result"]!["tools"]!.AsArray()
            .Select(t => t!["name"]!.GetValue<string>()).ToList();

        Assert.Equal(8, names.Count);
        Assert.Contains("list_workspaces", names);
        Assert.Contains("create_task", names);
        Assert.Contains("move_task", names);
    }

    [Fact]
    public async Task WithoutToken_Returns401()
    {
        var response = await SendAsync(HttpMethod.Post, "/mcp",
            body: new { jsonrpc = "2.0", id = 1, method = "initialize" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Call_ListWorkspaces_ReturnsPayload()
    {
        var (token, _) = await RegisterAsync("mcp-ws@taskforge.dev");
        await CreateWorkspaceAsync(token, "MCP WS");

        var result = await RpcAsync(token, new
        {
            jsonrpc = "2.0", id = 1, method = "tools/call",
            @params = new { name = "list_workspaces", arguments = new { } },
        });

        Assert.False(result["result"]!["isError"]!.GetValue<bool>());
        var text = result["result"]!["content"]![0]!["text"]!.GetValue<string>();
        Assert.Contains("MCP WS", text);
    }

    [Fact]
    public async Task Call_CreateAndMoveTask_RoundTrips()
    {
        var (token, _) = await RegisterAsync("mcp-task@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(token);
        var projectId = await CreateProjectAsync(token, wsId);

        var created = await RpcAsync(token, new
        {
            jsonrpc = "2.0", id = 1, method = "tools/call",
            @params = new { name = "create_task", arguments = new { projectId, title = "MCP task" } },
        });
        Assert.False(created["result"]!["isError"]!.GetValue<bool>());

        var createdNode = JsonNode.Parse(created["result"]!["content"]![0]!["text"]!.GetValue<string>())!;
        Assert.Equal("Todo", createdNode["status"]!.GetValue<string>());
        var taskId = createdNode["id"]!.GetValue<int>();

        var moved = await RpcAsync(token, new
        {
            jsonrpc = "2.0", id = 2, method = "tools/call",
            @params = new { name = "move_task", arguments = new { taskId, status = "InProgress" } },
        });
        Assert.False(moved["result"]!["isError"]!.GetValue<bool>());

        var detail = await RpcAsync(token, new
        {
            jsonrpc = "2.0", id = 3, method = "tools/call",
            @params = new { name = "get_task", arguments = new { taskId } },
        });
        var detailText = detail["result"]!["content"]![0]!["text"]!.GetValue<string>();
        Assert.Contains("\"status\":\"InProgress\"", detailText);
    }

    [Fact]
    public async Task Call_UnknownTool_ReturnsJsonRpcError()
    {
        var (token, _) = await RegisterAsync("mcp-unknown@taskforge.dev");
        var result = await RpcAsync(token, new
        {
            jsonrpc = "2.0", id = 1, method = "tools/call",
            @params = new { name = "no_such_tool", arguments = new { } },
        });

        Assert.Equal(-32601, result["error"]!["code"]!.GetValue<int>());
    }

    [Fact]
    public async Task Call_OtherUsersWorkspace_ReturnsToolError()
    {
        var (ownerToken, _) = await RegisterAsync("mcp-owner@taskforge.dev");
        var wsId = await CreateWorkspaceAsync(ownerToken);

        var (strangerToken, _) = await RegisterAsync("mcp-stranger@taskforge.dev");
        var result = await RpcAsync(strangerToken, new
        {
            jsonrpc = "2.0", id = 1, method = "tools/call",
            @params = new { name = "list_projects", arguments = new { workspaceId = wsId } },
        });

        Assert.True(result["result"]!["isError"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Notification_Returns202()
    {
        var (token, _) = await RegisterAsync("mcp-notify@taskforge.dev");
        var response = await SendAsync(HttpMethod.Post, "/mcp", token,
            new { jsonrpc = "2.0", method = "notifications/initialized" });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
    }

    [Fact]
    public async Task Call_WrongTypeArgument_ReturnsToolError_NotHttp500()
    {
        var (token, _) = await RegisterAsync("mcp-wrongtype@taskforge.dev");
        var result = await RpcAsync(token, new
        {
            jsonrpc = "2.0", id = 1, method = "tools/call",
            @params = new { name = "get_task", arguments = new { taskId = "not-a-number" } },
        });

        // Yanlış tip argüman HTTP 500 değil, JSON-RPC isError:true dönmeli.
        Assert.True(result["result"]!["isError"]!.GetValue<bool>());
    }

    [Fact]
    public async Task WrongTypeMethod_ReturnsInvalidRequest()
    {
        var (token, _) = await RegisterAsync("mcp-badmethod@taskforge.dev");
        var result = await RpcAsync(token, new { jsonrpc = "2.0", id = 1, method = 42 });

        Assert.Equal(-32600, result["error"]!["code"]!.GetValue<int>());
    }
}