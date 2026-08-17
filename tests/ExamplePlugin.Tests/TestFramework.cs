using System.Reflection;

namespace ExamplePlugin.Tests;

[AttributeUsage(AttributeTargets.Method)]
internal sealed class FactAttribute : Attribute;

internal static class Assert
{
    public static void True(bool condition)
    {
        if (!condition)
        {
            throw new InvalidOperationException("Expected true, but found false.");
        }
    }

    public static void False(bool condition) => True(!condition);

    public static void Equal<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException($"Expected '{expected}', but found '{actual}'.");
        }
    }

    public static void Same(object expected, object? actual)
    {
        if (!ReferenceEquals(expected, actual))
        {
            throw new InvalidOperationException("Expected both values to reference the same object.");
        }
    }

    public static void Contains(string expectedSubstring, string? actual)
    {
        if (actual is null || !actual.Contains(expectedSubstring, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Expected text to contain '{expectedSubstring}'.");
        }
    }

    public static T Throws<T>(Action action)
        where T : Exception => (T)ThrowsAny<T>(action);

    public static Exception ThrowsAny<T>(Action action)
        where T : Exception
    {
        try
        {
            action();
        }
        catch (T exception)
        {
            return exception;
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException(
                $"Expected {typeof(T).Name}, but found {exception.GetType().Name}.",
                exception);
        }

        throw new InvalidOperationException($"Expected {typeof(T).Name}, but no exception was thrown.");
    }
}

internal static class Program
{
    public static async Task<int> Main()
    {
        var tests = typeof(ExamplePluginTests).GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .Where(method => method.GetCustomAttribute<FactAttribute>() is not null)
            .OrderBy(method => method.Name, StringComparer.Ordinal)
            .ToList();
        var failures = new List<string>();

        foreach (var test in tests)
        {
            try
            {
                var instance = new ExamplePluginTests();
                var result = test.Invoke(instance, parameters: null);
                if (result is Task task)
                {
                    await task.ConfigureAwait(false);
                }

                Console.WriteLine($"PASS {test.Name}");
            }
            catch (Exception exception)
            {
                var failure = exception is TargetInvocationException { InnerException: not null }
                    ? exception.InnerException
                    : exception;
                failures.Add($"FAIL {test.Name}: {failure!.Message}");
            }
        }

        foreach (var failure in failures)
        {
            Console.Error.WriteLine(failure);
        }

        Console.WriteLine($"{tests.Count - failures.Count}/{tests.Count} tests passed.");
        return failures.Count == 0 ? 0 : 1;
    }
}
