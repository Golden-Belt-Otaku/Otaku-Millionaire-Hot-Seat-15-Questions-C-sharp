using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace Otaku_Millionaire_Hot_Seat.Tests
{
    /// <summary>Marks a public static parameterless method as a test.</summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TestAttribute : Attribute
    {
    }

    /// <summary>Thrown by <see cref="Check"/> when an expectation is not met.</summary>
    public sealed class CheckFailedException : Exception
    {
        public CheckFailedException(string message)
            : base(message)
        {
        }
    }

    /// <summary>Minimal assertions, so the tests need no packages.</summary>
    public static class Check
    {
        public static void True(bool condition, string what)
        {
            if (!condition)
            {
                throw new CheckFailedException("Expected true: " + what);
            }
        }

        public static void False(bool condition, string what)
        {
            if (condition)
            {
                throw new CheckFailedException("Expected false: " + what);
            }
        }

        public static void Equal<T>(T expected, T actual, string what)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new CheckFailedException(
                    what + ": expected <" + Show(expected) + "> but was <" + Show(actual) + ">");
            }
        }

        public static void Sequence<T>(IEnumerable<T> expected, IEnumerable<T> actual, string what)
        {
            List<T> e = expected.ToList();
            List<T> a = actual == null ? null : actual.ToList();
            if (a == null || !e.SequenceEqual(a))
            {
                throw new CheckFailedException(
                    what + ": expected [" + string.Join(", ", e.Select(x => Show(x))) + "] but was " +
                    (a == null ? "null" : "[" + string.Join(", ", a.Select(x => Show(x))) + "]"));
            }
        }

        public static void Contains(string fragment, string text, string what)
        {
            if (text == null || text.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) < 0)
            {
                throw new CheckFailedException(what + ": expected text containing \"" + fragment + "\" but was \"" + text + "\"");
            }
        }

        public static void Throws<TException>(Action action, string what)
            where TException : Exception
        {
            try
            {
                action();
            }
            catch (TException)
            {
                return;
            }

            throw new CheckFailedException(what + ": expected " + typeof(TException).Name + " to be thrown");
        }

        private static string Show(object value)
        {
            return value == null ? "null" : Convert.ToString(value, CultureInfo.InvariantCulture);
        }
    }

    internal static class TestRunner
    {
        /// <summary>
        /// Runs every [Test] method in this assembly. An optional argument filters by class or method name.
        /// Returns 0 when everything passes, 1 otherwise.
        /// </summary>
        [STAThread]
        private static int Main(string[] args)
        {
            string filter = args.Length > 0 ? args[0] : null;
            int passed = 0;
            var failures = new List<string>();

            IEnumerable<MethodInfo> tests = Assembly.GetExecutingAssembly()
                .GetTypes()
                .OrderBy(t => t.Name, StringComparer.Ordinal)
                .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .Where(m => m.GetCustomAttribute<TestAttribute>() != null)
                    .OrderBy(m => m.Name, StringComparer.Ordinal));

            foreach (MethodInfo test in tests)
            {
                string name = test.DeclaringType.Name + "." + test.Name;
                if (filter != null && name.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                try
                {
                    test.Invoke(null, null);
                    passed++;
                    Console.WriteLine("PASS  " + name);
                }
                catch (TargetInvocationException ex)
                {
                    Exception inner = ex.InnerException ?? ex;
                    string detail = inner is CheckFailedException
                        ? inner.Message
                        : inner.GetType().Name + ": " + inner.Message + Environment.NewLine + inner.StackTrace;
                    failures.Add(name + Environment.NewLine + "      " + detail);
                    Console.WriteLine("FAIL  " + name);
                    Console.WriteLine("      " + detail);
                }
            }

            Console.WriteLine();
            Console.WriteLine(passed + " passed, " + failures.Count + " failed.");
            if (failures.Count > 0)
            {
                Console.WriteLine();
                Console.WriteLine("Failures:");
                foreach (string failure in failures)
                {
                    Console.WriteLine("  " + failure);
                }
            }

            return failures.Count == 0 && passed > 0 ? 0 : 1;
        }
    }
}
