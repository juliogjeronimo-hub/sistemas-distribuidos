using System.Globalization;
using System.Text;

// The adapter only controls argv, so the scenario is read from the first line of the input file.
return Run(args);

static int Run(string[] args)
{
    var inputPath = args[0];
    var directive = File.ReadLines(inputPath, Encoding.UTF8).FirstOrDefault() ?? string.Empty;

    var separator = directive.IndexOf(':');
    var kind = separator < 0 ? directive : directive[..separator];
    var payload = separator < 0 ? string.Empty : directive[(separator + 1)..];

    switch (kind)
    {
        case "echo-args":
            WriteStdout(string.Join('\n', args));
            return 0;
        case "text":
            WriteStdout(payload);
            return 0;
        case "empty":
            return 0;
        case "stderr-ok":
            WriteStderr("warning: diagnostic message");
            WriteStdout(payload);
            return 0;
        case "fail":
            var failParts = payload.Split(':', 2);
            WriteStderr(failParts[1]);
            return int.Parse(failParts[0], CultureInfo.InvariantCulture);
        case "sleep":
            Thread.Sleep(Timeout.Infinite);
            return 0;
        default:
            WriteStderr($"unknown directive: {kind}");
            return 2;
    }
}

static void WriteStdout(string text) => WriteRaw(Console.OpenStandardOutput(), text);

static void WriteStderr(string text) => WriteRaw(Console.OpenStandardError(), text);

static void WriteRaw(Stream stream, string text)
{
    using (stream)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        stream.Write(bytes);
        stream.Flush();
    }
}
