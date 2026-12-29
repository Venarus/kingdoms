// Small stand-in for the parts of NUnit the tests use, so they run without Unity.
// Inside Unity the same test files run against the real NUnit.
using System;
using System.Collections;
using System.Linq;
using System.Reflection;

namespace NUnit.Framework
{
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TestAttribute : Attribute
    {
    }

    public sealed class AssertionException : Exception
    {
        public AssertionException(string message) : base(message)
        {
        }
    }

    public delegate void TestDelegate();

    public static class Assert
    {
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new AssertionException(message);
        }

        public static void AreEqual(object expected, object actual) => Check(Equals(expected, actual), $"expected {expected}, got {actual}");

        public static void AreEqual(double expected, double actual, double delta) => Check(Math.Abs(expected - actual) <= delta, $"expected {expected}, got {actual}");

        public static void IsTrue(bool value, string message = "expected true") => Check(value, message);

        public static void IsFalse(bool value, string message = "expected false") => Check(!value, message);

        public static void Greater(double a, double b, string message = null)
        {
            if (!(a > b)) throw new AssertionException($"expected {a} > {b} {message}");
        }



        public static void Greater(int a, int b, string message = "") => Check(a > b, $"expected {a} > {b} {message}");

        public static void Less(double a, double b, string message = "") => Check(a < b, $"expected {a} < {b} {message}");

        public static void LessOrEqual(int a, int b) => Check(a <= b, $"expected {a} <= {b}");

        public static void Throws<T>(TestDelegate code) where T : Exception
        {
            try
            {
                code();
            }
            catch (T)
            {
                return;
            }
            throw new AssertionException($"expected {typeof(T).Name}");
        }
    }

    public static class CollectionAssert
    {
        public static void AreEqual(IEnumerable expected, IEnumerable actual)
        {
            object[] a = expected.Cast<object>().ToArray();
            object[] b = actual.Cast<object>().ToArray();
            if (!a.SequenceEqual(b)) throw new AssertionException($"collections differ ({a.Length} and {b.Length} items)");
        }
    }

    public static class Runner
    {
        public static int Main()
        {
            int passed = 0;
            int failed = 0;
            foreach (Type type in Assembly.GetExecutingAssembly().GetTypes().OrderBy(t => t.Name))
            {
                foreach (MethodInfo method in type.GetMethods().Where(m => m.GetCustomAttribute<TestAttribute>() != null))
                {
                    try
                    {
                        method.Invoke(Activator.CreateInstance(type), null);
                        passed += 1;
                        Console.WriteLine($"PASS {type.Name}.{method.Name}");
                    }
                    catch (TargetInvocationException error)
                    {
                        failed += 1;
                        Console.WriteLine($"FAIL {type.Name}.{method.Name}: {error.InnerException.GetType().Name}: {error.InnerException.Message}");
                        Console.WriteLine(error.InnerException.StackTrace);
                    }
                }
            }
            Console.WriteLine($"{passed} passed, {failed} failed");
            return failed == 0 ? 0 : 1;
        }
    }
}
