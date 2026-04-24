using FluentAssertions;
using Violet.Application.Notifications;
using Xunit;

namespace Violet.Infrastructure.Tests.Notifications;

/// <summary>
/// Plan-002 T15 — substitution + unknown-template behaviour for the
/// built-in template renderer.
/// </summary>
public class TemplateRendererTests
{
    [Fact]
    public void Reminder_Template_Substitutes_TaskTitle_And_DueAt()
    {
        var renderer = new BuiltInNotificationTemplateRenderer();
        var rendered = renderer.Render("reminder_task_due",
            new Dictionary<string, string> { ["taskTitle"] = "ship docs", ["dueAt"] = "in 2h" });
        rendered.Subject.Should().Contain("ship docs").And.NotContain("{{");
        rendered.Body.Should().Contain("ship docs").And.Contain("in 2h").And.NotContain("{{");
        rendered.PlaintextBody.Should().Contain("ship docs");
    }

    [Fact]
    public void Unknown_Template_Surfaces_Id_In_Body()
    {
        var renderer = new BuiltInNotificationTemplateRenderer();
        var rendered = renderer.Render("does_not_exist", new Dictionary<string, string>());
        rendered.Body.Should().Contain("does_not_exist");
    }

    [Fact]
    public void Knows_Returns_True_For_Catalogue_Entries()
    {
        var renderer = new BuiltInNotificationTemplateRenderer();
        renderer.Knows("test_delivery").Should().BeTrue();
        renderer.Knows("not_a_template").Should().BeFalse();
    }
}
