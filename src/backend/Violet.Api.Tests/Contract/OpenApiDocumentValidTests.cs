using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi.Readers;
using Swashbuckle.AspNetCore.Swagger;
using Violet.Api.Tests.Infrastructure;
using Xunit;

namespace Violet.Api.Tests.Contract;

/// <summary>
/// Plan-007 T34 — builds the OpenAPI document at test time (or loads it from
/// <c>artifacts/swagger.json</c> when produced by a CI pre-step) and asserts
/// <c>Microsoft.OpenApi.Readers</c> reports zero diagnostic errors so drift
/// fails the build before the SPA client generator sees it.
/// </summary>
public class OpenApiDocumentValidTests : IClassFixture<VioletWebAppFactory>
{
    private readonly VioletWebAppFactory _factory;

    public OpenApiDocumentValidTests(VioletWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public void OpenApiDocument_Has_Zero_Diagnostic_Errors()
    {
        // Prefer a pre-generated artifact when CI runs `dotnet swagger tofile`.
        var artifactPath = Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "..", "..", "artifacts", "swagger.json");
        string json;
        if (File.Exists(artifactPath))
        {
            json = File.ReadAllText(artifactPath);
        }
        else
        {
            // Fall back to generating the document in-process from the hosted
            // Swashbuckle provider; this is what every local run exercises.
            using var scope = _factory.Services.CreateScope();
            var provider = scope.ServiceProvider.GetRequiredService<ISwaggerProvider>();
            var doc = provider.GetSwagger("v1");
            doc.Should().NotBeNull();
            using var ms = new MemoryStream();
            using (var writer = new StreamWriter(ms, leaveOpen: true))
            {
                var jsonWriter = new Microsoft.OpenApi.Writers.OpenApiJsonWriter(writer);
                doc.SerializeAsV3(jsonWriter);
                writer.Flush();
            }
            json = System.Text.Encoding.UTF8.GetString(ms.ToArray());
        }

        var reader = new OpenApiStringReader();
        var parsed = reader.Read(json, out var diagnostic);

        parsed.Should().NotBeNull();
        diagnostic.Errors.Should().BeEmpty(
            "OpenAPI errors block the TypeScript client generator (ADR-007 §OpenAPI generation)");
    }
}
