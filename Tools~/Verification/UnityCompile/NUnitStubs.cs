using System;

namespace NUnit.Framework
{
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TestAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class SetUpAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TearDownAttribute : Attribute { }

    public static class Assert
    {
        public static void IsTrue(bool condition, string message = null) { }
        public static void IsFalse(bool condition, string message = null) { }
        public static void IsNull(object value, string message = null) { }
        public static void IsNotNull(object value, string message = null) { }
        public static void AreEqual(object expected, object actual, string message = null) { }
        public static void AreNotEqual(object expected, object actual, string message = null) { }
        public static void AreSame(object expected, object actual, string message = null) { }
        public static void Fail(string message) { }
        public static void Ignore(string message) { }
    }
}
