using AgroLens.Climate.Infrastructure.Influx;
using Xunit;

namespace AgroLens.Climate.Infrastructure.UnitTests;

public class InfluxCsvParserTests
{
    private const string Annotations =
        "#datatype,string,long,dateTime:RFC3339,double,string\r\n#group,false,false,false,false,true\r\n#default,_result,,,,\r\n";

    [Fact]
    public void Parse_SingleTable_ReturnsReadings()
    {
        var csv = Annotations +
            ",result,table,_time,_value,sensor\r\n" +
            ",,0,2026-11-10T17:00:00Z,27.4,greenhouse-1\r\n" +
            ",,0,2026-11-10T17:10:00Z,27.9,greenhouse-1\r\n\r\n";

        var readings = InfluxCsvParser.Parse(csv, "sensor");

        Assert.Equal(2, readings.Count);
        Assert.Equal(27.4m, readings[0].Value);
        Assert.Equal("greenhouse-1", readings[0].Sensor);
        Assert.Equal(TimeSpan.Zero, readings[0].Timestamp.Offset);
    }

    [Fact]
    public void Parse_MultipleTables_MergesAndSortsByTime()
    {
        var csv = Annotations +
            ",result,table,_time,_value,sensor\r\n" +
            ",,0,2026-11-10T17:20:00Z,20.0,a\r\n\r\n" +
            Annotations +
            ",result,table,_time,_value,sensor\r\n" +
            ",,1,2026-11-10T17:10:00Z,21.5,b\r\n\r\n";

        var readings = InfluxCsvParser.Parse(csv, "sensor");

        Assert.Equal(["b", "a"], readings.Select(r => r.Sensor));
    }

    [Fact]
    public void Parse_MissingSensorColumnOrEmptyBody_ReturnsNullSensorOrEmpty()
    {
        var csv = ",result,table,_time,_value\r\n,,0,2026-11-10T17:00:00Z,25\r\n";

        Assert.Null(InfluxCsvParser.Parse(csv, "sensor")[0].Sensor);
        Assert.Empty(InfluxCsvParser.Parse(string.Empty, "sensor"));
    }

    [Fact]
    public void Parse_ErrorResponse_Throws()
    {
        Assert.Throws<FormatException>(() => InfluxCsvParser.Parse("error,reference\r\nboom,897\r\n", "sensor"));
    }
}
