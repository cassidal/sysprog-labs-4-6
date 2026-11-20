extern alias lab5;
extern alias lab6;

using System.Reflection;

namespace Sysprog.WindowsTests;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        var failures = 0;
        foreach (var (name, create) in new (string, Func<Form>)[]
        {
            ("Lab5", () => new lab5::Sysprog.App.MainWindow()),
            ("Lab6", () => new lab6::Sysprog.App.MainWindow()),
        })
        {
            try
            {
                Console.WriteLine($"{name}: constructing the startup window...");
                using var form = create();
                var mode = Field<ComboBox>(form, "_mode");
                var run = Field<Button>(form, "_run");
                var step = Field<Button>(form, "_step");
                var reset = Field<Button>(form, "_reset");
                var errors = Field<TextBox>(form, "_errors");
                var output = Field<DataGridView>(form, "_objectCode");

                Require(mode.SelectedIndex == 0, "Mixed addressing must be selected before showing the form");
                Require(run.Enabled && step.Enabled, "Assembly must be available immediately after construction");
                form.Show();
                Application.DoEvents();
                Require(form.Visible, "Startup window must be visible");
                run.PerformClick();
                Require(errors.TextLength == 0, "Default example failed: " + errors.Text);
                Require(output.Rows.Count > 0 && !run.Enabled, "Default example must finish");

                for (var index = 0; index < mode.Items.Count; index++)
                {
                    mode.SelectedIndex = index;
                    reset.PerformClick();
                    Require(run.Enabled && step.Enabled, "Changing addressing mode must allow assembly");
                    var assembler = Field<object>(form, "_assembler");
                    var actualMode = assembler.GetType().GetProperty("AddressingMode")!.GetValue(assembler)!.ToString();
                    Require(actualMode == new[] { "Mixed", "DirectOnly", "RelativeOnly" }[index],
                        "Selected addressing mode must be passed to the assembler");
                    step.PerformClick();
                    Require(errors.TextLength == 0, "START failed: " + errors.Text);
                    Require(output.Rows.Count == 1, "First step must produce the header");
                }
                Console.WriteLine($"PASS {name}: startup, default example, and all addressing modes");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"FAIL {name}: {ex}");
                failures++;
            }
        }
        return failures == 0 ? 0 : 1;
    }

    private static T Field<T>(Form form, string name) =>
        (T)form.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(form)!;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
