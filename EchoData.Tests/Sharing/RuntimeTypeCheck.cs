using System.Runtime.InteropServices;

namespace EchoData.Tests.Sharing;

internal static class RuntimeTypeCheck
{
    public static void AssertRuntimeOnly(Type type)
    {
        var runtimeDirectory = Path.GetFullPath(RuntimeEnvironment.GetRuntimeDirectory());
        var offenders = new List<string>();
        Collect(type, runtimeDirectory, offenders, new HashSet<Type>());
        if (offenders.Count > 0)
            Assert.Fail($"Not runtime types of {type}: {string.Join(", ", offenders)}");
    }

    private static void Collect(Type type, string runtimeDirectory, List<string> offenders, HashSet<Type> seen)
    {
        if (!seen.Add(type))
            return;

        var location = type.Assembly.Location;
        var directory = location.Length == 0 ? "" : Path.GetFullPath(Path.GetDirectoryName(location)! + Path.DirectorySeparatorChar);
        if (!string.Equals(directory, runtimeDirectory, StringComparison.Ordinal))
            offenders.Add($"{type} ({type.Assembly.GetName().Name})");

        if (type.HasElementType)
            Collect(type.GetElementType()!, runtimeDirectory, offenders, seen);
        if (type.IsGenericType)
            foreach (var argument in type.GetGenericArguments())
                Collect(argument, runtimeDirectory, offenders, seen);
    }
}
