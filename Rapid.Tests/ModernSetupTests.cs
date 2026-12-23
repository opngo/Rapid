using Rapid.Setup;
namespace Rapid.Tests;
public static partial class Program
{
    private static async Task RunModernSetupTests(Runner runner)
    {
        await runner.Run("modern setup defaults to visible install without data deletion", () => {
            var options = SetupOptions.Parse([]);
            Assert.False(options.Silent || options.Uninstall || options.DeleteData, "safe defaults");
            return Task.CompletedTask;
        });
        await runner.Run("modern setup only accepts explicit silent and uninstall/delete flags", () => {
            var options = SetupOptions.Parse(["/s", "--UNINSTALL", "/deletesettings"]);
            Assert.True(options.Silent && options.Uninstall && options.DeleteData, "explicit consent flags");
            foreach (var args in new[] { new[] { "/DELETESETTINGS" }, new[] { "/D=C:\\other" }, new[] { "--run=anything" } }) {
                var failed = false; try { SetupOptions.Parse(args); } catch (ArgumentException) { failed = true; }
                Assert.True(failed, "unsafe/unrecognized combination refused");
            }
            return Task.CompletedTask;
        });
        await runner.Run("modern install and repair use a silent no-shell backend without deletion", () => {
            foreach (var action in new[] { SetupAction.Install, SetupAction.Repair }) {
                var plan = SetupEngine.CreateStartInfo("C:\\space folder\\engine.exe", "C:\\space folder", action, false);
                Assert.False(plan.UseShellExecute, "no shell expansion");
                Assert.Equal("/S", plan.ArgumentList.Single(), "silent engine only");
                Assert.Equal("C:\\space folder\\engine.exe", plan.FileName, "literal executable");
            }
            return Task.CompletedTask;
        });
        await runner.Run("optional file associations reach the backend only after explicit selection", () => {
            var plan = SetupEngine.CreateStartInfo("engine.exe", "temp", SetupAction.Install, false, true, true, true);
            Assert.True(plan.ArgumentList.SequenceEqual(new[] { "/S", "/TORRENT", "/MAGNETFILE", "/MAGNETPROTOCOL" }), "three independent explicit flags");
            var repair = SetupEngine.CreateStartInfo("engine.exe", "temp", SetupAction.Repair, false, true, false, false);
            Assert.True(repair.ArgumentList.SequenceEqual(new[] { "/S", "/TORRENT" }), "only requested association");
            var remove = SetupEngine.CreateStartInfo("engine.exe", "temp", SetupAction.Uninstall, false, true, true, true);
            Assert.False(remove.Arguments.Contains("MAGNET") || remove.Arguments.Contains("TORRENT"), "uninstall cannot register associations");
            return Task.CompletedTask;
        });
        await runner.Run("modern uninstall keeps data by default and awaits direct temporary engine", () => {
            var plan = SetupEngine.CreateStartInfo("engine.exe", "temp", SetupAction.Uninstall, false);
            Assert.Equal("/S _?=" + SetupEngine.InstallDirectory, plan.Arguments, "fixed install path is last unquoted NSIS tail");
            Assert.False(plan.Arguments.Contains("DELETESETTINGS"), "no implicit deletion");
            var delete = SetupEngine.CreateStartInfo("engine.exe", "temp", SetupAction.Uninstall, true);
            Assert.Equal("/S /DELETESETTINGS _?=" + SetupEngine.InstallDirectory, delete.Arguments, "explicit deletion");
            return Task.CompletedTask;
        });
        await runner.Run("modern repair and install refuse app-data deletion", () => {
            foreach (var action in new[] { SetupAction.Install, SetupAction.Repair }) {
                var failed = false; try { SetupEngine.CreateStartInfo("engine.exe", "temp", action, true); } catch (ArgumentException) { failed = true; }
                Assert.True(failed, "deletion blocked");
            }
            return Task.CompletedTask;
        });
    }
}
