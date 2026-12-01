using System.Globalization;
using System.Text;
using AgroLens.Climate.Domain.Temperatures;

namespace AgroLens.Climate.Infrastructure.Influx;

public static class InfluxCsvParser
{
    public static IReadOnlyList<TemperatureReading> Parse(string csv, string sensorTag)
    {
        ArgumentNullException.ThrowIfNull(csv);

        var readings = new List<TemperatureReading>();
        var timeIndex = -1;
        var valueIndex = -1;
        var sensorIndex = -1;
        var hasHeader = false;

        using var reader = new StringReader(csv);
        while (reader.ReadLine() is { } line)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                hasHeader = false;
                continue;
            }

            if (line[0] == '#')
            {
                continue;
            }

            var cells = SplitCells(line);

            if (!hasHeader)
            {
                if (cells.Contains("error"))
                {
                    throw new FormatException("InfluxDB returned an error response.");
                }

                timeIndex = cells.IndexOf("_time");
                valueIndex = cells.IndexOf("_value");
                sensorIndex = cells.IndexOf(sensorTag);
                if (timeIndex < 0 || valueIndex < 0)
                {
                    throw new FormatException("InfluxDB CSV header lacks _time or _value columns.");
                }

                hasHeader = true;
                continue;
            }

            if (cells.Count <= Math.Max(timeIndex, valueIndex) || cells[valueIndex].Length == 0)
            {
                continue;
            }

            var timestamp = DateTimeOffset.Parse(
                cells[timeIndex], CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal).ToUniversalTime();
            var value = decimal.Parse(cells[valueIndex], NumberStyles.Float, CultureInfo.InvariantCulture);
            var sensor = sensorIndex >= 0 && sensorIndex < cells.Count && cells[sensorIndex].Length > 0
                ? cells[sensorIndex]
                : null;

            readings.Add(new TemperatureReading(timestamp, value, sensor));
        }

        return readings.OrderBy(r => r.Timestamp).ToList();
    }

    private static List<string> SplitCells(string line)
    {
        var cells = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (inQuotes)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else if (c == '"')
                {
                    inQuotes = false;
                }
                else
                {
                    current.Append(c);
                }
            }
            else if (c == '"')
            {
                inQuotes = true;
            }
            else if (c == ',')
            {
                cells.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }

        cells.Add(current.ToString());
        return cells;
    }
}
