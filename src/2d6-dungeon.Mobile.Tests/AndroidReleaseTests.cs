using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace c5m._2d6Dungeon.Mobile.Tests;

/// <summary>
/// A release signed with another key, or not newer, cannot be installed over the one before (#286).
/// The project properties are evaluated by MSBuild without the Android workload, the scripts of the workflow
/// are run by bash with stand-ins for the tools, and only what GitHub itself decides is read as text.
/// </summary>
public class AndroidReleaseTests
{
    private const string KeystoreFile = "release.keystore";

    private static readonly string Workflow = File.ReadAllText(Path.Combine(
        MobileSources.SourceRoot, "..", ".github", "workflows", "build-android-apk.yml")).ReplaceLineEndings("\n");

    [Theory]
    [InlineData("0.6.5", "605")]
    [InlineData("0.7.0", "700")]
    [InlineData("1.0", "10000")]
    [InlineData("1.2.3", "10203")]
    [InlineData("12.34.56", "123456")]
    public void The_version_code_grows_with_the_version(string version, string code)
    {
        var properties = Evaluate(["Version=" + version], []);

        Assert.Equal(version, properties["ApplicationDisplayVersion"]);
        Assert.Equal(code, properties["ApplicationVersion"]);
    }

    [Fact]
    public void A_release_build_given_a_keystore_signs_with_it()
    {
        var properties = Evaluate(["Configuration=Release"], new()
        {
            ["ANDROID_KEYSTORE_PATH"] = "my.keystore",
            ["ANDROID_KEYSTORE_ALIAS"] = "my-alias",
        });

        Assert.Equal("true", properties["AndroidKeyStore"]);
        Assert.Equal("my.keystore", properties["AndroidSigningKeyStore"]);
        Assert.Equal("my-alias", properties["AndroidSigningKeyAlias"]);
        // "env:" keeps the password off every command line.
        Assert.Equal("env:ANDROID_KEYSTORE_PASSWORD", properties["AndroidSigningKeyPass"]);
        Assert.Equal("env:ANDROID_KEYSTORE_PASSWORD", properties["AndroidSigningStorePass"]);
    }

    [Theory]
    [InlineData("Release", "")]
    [InlineData("Debug", "my.keystore")]
    public void Other_builds_keep_the_debug_key(string configuration, string keystore)
    {
        var properties = Evaluate(["Configuration=" + configuration], new() { ["ANDROID_KEYSTORE_PATH"] = keystore });

        Assert.Equal(string.Empty, properties["AndroidKeyStore"]);
        Assert.Equal(string.Empty, properties["AndroidSigningKeyStore"]);
    }

    [Fact]
    public void The_workflow_runs_for_pull_requests_version_tags_published_releases_and_by_hand()
    {
        var triggers = Block(Workflow, "on:").Split('\n')
            .Where(line => line.Trim().Length > 0 && !line.TrimStart().StartsWith('#'));

        Assert.Equal(["  pull_request:", "  push:", "    tags:", "      - \"v*\"", "  release:", "    types: [published]", "  workflow_dispatch:"], triggers);
    }

    [Fact]
    public void A_pull_request_never_reaches_the_job_that_signs()
    {
        Assert.Contains("\n    if: github.event_name != 'pull_request'\n", Block(Workflow, "  build-apk:"));
    }

    [Fact]
    public void A_pull_request_compiles_the_app_without_secrets()
    {
        var job = Block(Workflow, "  compile-check:");

        Assert.Contains("\n    if: github.event_name == 'pull_request'\n", job);
        Assert.Contains("run: dotnet build \"$PROJECT\" -f net10.0-android\n", job);
        Assert.DoesNotContain("secrets.", job);
    }

    // GitHub evaluates these expressions, so they are compared as text.
    [Fact]
    public void The_steps_hand_the_signing_choice_and_the_keystore_to_each_other()
    {
        const string releaseOnly = "if: steps.signing.outputs.mode == 'release'\n";
        var publish = Step("Publish the APK");

        Assert.Contains("\n      signing: ${{ steps.signing.outputs.mode }}\n", Block(Workflow, "  build-apk:"));
        Assert.Contains("\n        id: signing\n", Step("Choose the signing key"));
        Assert.Contains(releaseOnly, Step("Decode and check the keystore"));

        Assert.Contains("ANDROID_KEYSTORE_PATH: ${{ steps.signing.outputs.mode == 'release' && format('{0}/"
            + KeystoreFile + "', runner.temp) || '' }}\n", publish);
        Assert.Contains("ANDROID_KEYSTORE_ALIAS: ${{ secrets.ANDROID_KEYSTORE_ALIAS }}\n", publish);
        Assert.Contains("ANDROID_KEYSTORE_PASSWORD: ${{ secrets.ANDROID_KEYSTORE_PASSWORD }}\n", publish);
        Assert.Contains("dotnet publish \"$PROJECT\" -f net10.0-android -c Release ", publish);

        var check = Step("Check the signature and version code");
        Assert.Contains("MODE: ${{ steps.signing.outputs.mode }}\n", check);
        Assert.Contains("VERSION_NAME: ${{ steps.version.outputs.name }}\n", check);
        Assert.Contains("VERSION_CODE: ${{ steps.version.outputs.code }}\n", check);
        Assert.DoesNotContain("continue-on-error", Workflow);
    }

    [Fact]
    public void Only_a_pushed_tag_or_published_release_signed_with_the_release_key_reaches_the_job_that_may_write()
    {
        var release = Block(Block(Workflow, "jobs:"), "  release:");

        Assert.Contains("\n    needs: build-apk\n", release);
        Assert.Contains("\n    if: (github.event_name == 'push' || github.event_name == 'release') "
            + "&& startsWith(github.ref, 'refs/tags/v') && needs.build-apk.outputs.signing == 'release'\n", release);
        Assert.Single(Regex.Matches(Workflow, "contents: write"));
        Assert.Contains("contents: write", release);
    }

    [BashTheory]
    [InlineData("push", "base64 alias password", "release")]
    [InlineData("workflow_dispatch", "base64 alias password", "release")]
    [InlineData("workflow_dispatch", "", "test")]
    [InlineData("push", "", null)]
    [InlineData("push", "alias password", null)]
    [InlineData("push", "base64 password", null)]
    [InlineData("push", "base64 alias", null)]
    [InlineData("workflow_dispatch", "base64", null)]
    [InlineData("workflow_dispatch", "alias password", null)]
    public void Only_a_manual_run_without_any_secret_may_use_the_debug_key(string @event, string secrets, string? mode)
    {
        using var runner = new Runner();
        var given = secrets.Split(' ');
        string Secret(string name) => given.Contains(name) ? "value" : string.Empty;

        var result = runner.RunStep("Choose the signing key", new()
        {
            ["GITHUB_EVENT_NAME"] = @event,
            ["ANDROID_KEYSTORE_BASE64"] = Secret("base64"),
            ["ANDROID_KEYSTORE_ALIAS"] = Secret("alias"),
            ["ANDROID_KEYSTORE_PASSWORD"] = Secret("password"),
        });

        Assert.True((mode is null) == (result.ExitCode != 0), result.Log);
        Assert.Equal(mode is null ? string.Empty : "mode=" + mode, runner.Read("output").Trim());
    }

    [BashTheory]
    [InlineData("tag", "v0.6.5", "0.6.5", true)]
    [InlineData("tag", "v0.7.0", "0.6.5", false)]
    [InlineData("tag", "0.6.5", "0.6.5", false)]
    [InlineData("branch", "main", "0.6.5", true)]
    [InlineData("branch", "main", "0.100.0", false)]
    public void A_tag_must_name_the_version_of_the_project(string refType, string refName, string version, bool accepted)
    {
        using var runner = new Runner();

        var result = runner.RunStep("Check the version", new()
        {
            ["GITHUB_REF_TYPE"] = refType,
            ["GITHUB_REF_NAME"] = refName,
            ["PROJECT"] = "app.csproj",
        }, $$"""
            dotnet() { case "$*" in *ApplicationDisplayVersion*) echo {{version}} ;; *) echo 605 ;; esac; }
            """);

        Assert.True(accepted == (result.ExitCode == 0), result.Log);
        Assert.Equal(accepted ? $"name={version}\ncode=605\n" : string.Empty, runner.Read("output"));
    }

    [BashFact]
    public void The_keystore_is_decoded_where_the_publish_step_looks_for_it()
    {
        using var runner = new Runner();

        var result = runner.RunStep("Decode and check the keystore", new()
        {
            ["ANDROID_KEYSTORE_BASE64"] = Convert.ToBase64String("the key"u8),
            ["ANDROID_KEYSTORE_ALIAS"] = "alias",
            ["ANDROID_KEYSTORE_PASSWORD"] = "password",
        }, "keytool() { :; }");

        Assert.True(result.ExitCode == 0, result.Log);
        Assert.Equal("the key", runner.Read(KeystoreFile));
    }

    [BashTheory]
    [InlineData("release", "release key", "605", "2d6-dungeon-v0.6.5.apk")]
    [InlineData("release", "another key", "605", null)]
    [InlineData("release", "release key", "1", null)]
    [InlineData("test", "another key", "605", "2d6-dungeon-v0.6.5-TEST-ONLY-debug-signed.apk")]
    public void Only_an_apk_with_the_expected_key_and_version_is_kept(string mode, string signedWith, string code, string? kept)
    {
        using var runner = new Runner();
        runner.Write("release.cer", "release key");
        runner.Write("publish/app-Signed.apk", "apk");
        var digest = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(signedWith)));
        runner.WriteTool("sdk/build-tools/36.0.0/apksigner", $"echo 'Signer #1 certificate SHA-256 digest: {digest}'");
        runner.WriteTool("sdk/build-tools/36.0.0/aapt2",
            $"echo \"package: name='app' versionCode='{code}' versionName='0.6.5'\"");

        var result = runner.RunStep("Check the signature and version code", new()
        {
            ["ANDROID_HOME"] = runner.PathOf("sdk"),
            ["MODE"] = mode,
            ["VERSION_NAME"] = "0.6.5",
            ["VERSION_CODE"] = "605",
        });

        Assert.True((kept is null) == (result.ExitCode != 0), result.Log);
        var apks = Directory.Exists(runner.PathOf("apk"))
            ? Directory.GetFiles(runner.PathOf("apk")).Select(Path.GetFileName)
            : [];
        Assert.Equal(kept is null ? [] : [kept], apks);
    }

    // The lines under a key of the workflow, as far as the next line that is not indented more than the key.
    private static string Block(string yaml, string key)
    {
        var indent = key.Length - key.TrimStart().Length;
        var start = Assert.Single(Regex.Matches(yaml, "^" + Regex.Escape(key) + "\n", RegexOptions.Multiline));
        var rest = yaml[(start.Index + start.Length)..];
        var end = Regex.Match(rest, $@"^ {{0,{indent}}}[^ \n#]", RegexOptions.Multiline);

        return "\n" + (end.Success ? rest[..end.Index] : rest);
    }

    private static string Step(string name) => Block(Workflow, "      - name: " + name);

    private static string Script(string step) =>
        string.Join('\n', Block(Step(step), "        run: |").Split('\n')
            .Select(line => line.StartsWith("          ", StringComparison.Ordinal) ? line[10..] : string.Empty));

    // MSBuild evaluates the property groups of the app's project alone: no SDK, so no workload.
    private static Dictionary<string, string> Evaluate(string[] globals, Dictionary<string, string> environment)
    {
        var app = XDocument.Load(Path.Combine(MobileSources.App, "2d6-dungeon.Mobile.csproj"));
        using var folder = new Runner();
        folder.Write("properties.proj", new XElement("Project", app.Root!.Elements("PropertyGroup")).ToString());

        string[] names = ["ApplicationDisplayVersion", "ApplicationVersion", "AndroidKeyStore", "AndroidSigningKeyStore",
            "AndroidSigningKeyAlias", "AndroidSigningKeyPass", "AndroidSigningStorePass"];
        var result = Runner.Start(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet",
            ["msbuild", folder.PathOf("properties.proj"), "-nologo", "-nodeReuse:false",
                "-getProperty:" + string.Join(',', names), .. globals.Select(global => "-p:" + global)],
            folder.PathOf("."),
            new()
            {
                ["ANDROID_KEYSTORE_PATH"] = string.Empty,
                ["ANDROID_KEYSTORE_ALIAS"] = string.Empty,
            }, environment);

        Assert.True(result.ExitCode == 0, result.Log);
        using var json = JsonDocument.Parse(result.Output);
        return json.RootElement.GetProperty("Properties").EnumerateObject()
            .ToDictionary(property => property.Name, property => property.Value.GetString()!);
    }

    private sealed record Result(int ExitCode, string Output, string Error)
    {
        public string Log => $"exit {ExitCode}\n{Output}\n{Error}";
    }

    /// <summary>A temporary folder standing for the runner's, where a step of the workflow can run.</summary>
    private sealed class Runner : IDisposable
    {
        private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("2d6-android-");

        // Forward slashes, which bash on Windows also takes.
        public string PathOf(string file) => Path.Combine(_folder.FullName, file).Replace('\\', '/');

        public string Read(string file) => File.Exists(PathOf(file)) ? File.ReadAllText(PathOf(file)) : string.Empty;

        public void Write(string file, string content)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PathOf(file))!);
            File.WriteAllText(PathOf(file), content);
        }

        public void WriteTool(string file, string command)
        {
            Write(file, "#!/bin/sh\n" + command + "\n");
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(PathOf(file), UnixFileMode.UserRead | UnixFileMode.UserExecute);
            }
        }

        // As GitHub runs a "run:" block without a shell key: bash -e.
        public Result RunStep(string step, Dictionary<string, string> environment, string standIns = "")
        {
            Write("step.sh", standIns + "\n" + Script(step));
            Write("output", string.Empty);

            return Start(BashFactAttribute.Bash!, ["--noprofile", "--norc", "-e", PathOf("step.sh")], _folder.FullName,
                new()
                {
                    ["RUNNER_TEMP"] = PathOf(".").TrimEnd('.', '/'),
                    ["GITHUB_OUTPUT"] = PathOf("output"),
                    ["GITHUB_ENV"] = PathOf("env"),
                }, environment);
        }

        public static Result Start(string program, string[] arguments, string folder,
            params Dictionary<string, string>[] environment)
        {
            var start = new ProcessStartInfo(program, arguments)
            {
                WorkingDirectory = folder,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            foreach (var (name, value) in environment.SelectMany(variables => variables))
            {
                start.Environment[name] = value;
            }

            using var process = Process.Start(start)!;
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(TimeSpan.FromMinutes(2)))
            {
                process.Kill(entireProcessTree: true);
                Assert.Fail(program + " did not end.");
            }

            return new Result(process.ExitCode, output.Result, error.Result);
        }

        public void Dispose() => _folder.Delete(recursive: true);
    }
}

/// <summary>
/// A test that runs bash. Linux, where the workflow and CI run, always has it. On Windows it is the one that comes
/// with Git (never the WSL one on the PATH), and without it the test is reported as skipped.
/// </summary>
internal sealed class BashFactAttribute : FactAttribute
{
    public static string? Bash { get; } = Find();

    public BashFactAttribute() => Skip = Bash is null ? "Git for Windows bash was not found." : null;

    private static string? Find()
    {
        if (!OperatingSystem.IsWindows())
        {
            return "bash";
        }

        // git.exe is in <Git>\cmd, <Git>\bin or <Git>\mingw64\bin
        var path = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        return path.Where(folder => File.Exists(Path.Combine(folder, "git.exe")))
            .SelectMany(folder => new[] { "..", Path.Combine("..", "..") }
                .Select(up => Path.GetFullPath(Path.Combine(folder, up, "bin", "bash.exe"))))
            .Prepend(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Git", "bin", "bash.exe"))
            .FirstOrDefault(File.Exists);
    }
}

/// <summary>The same for a theory.</summary>
internal sealed class BashTheoryAttribute : TheoryAttribute
{
    public BashTheoryAttribute() => Skip = BashFactAttribute.Bash is null ? "Git for Windows bash was not found." : null;
}
