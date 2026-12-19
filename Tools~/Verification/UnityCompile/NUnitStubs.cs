using System;

namespace NUnit.Framework
{
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = true)]
    public sealed class CategoryAttribute : Attribute
    {
        public CategoryAttribute(string name) { }
    }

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
        public static void AreEqual(float expected, float actual, float delta, string message = null) { }
        public static void AreEqual(double expected, double actual, double delta, string message = null) { }
        public static void AreEqual(double expected, double actual, double delta) { }
        public static void AreNotEqual(object expected, object actual, string message = null) { }
        public static void AreSame(object expected, object actual, string message = null) { }
        public static void AreNotSame(object expected, object actual, string message = null) { }
        public static void Greater(int arg1, int arg2, string message = null) { }
        public static void Greater(float arg1, float arg2, string message = null) { }
        public static void Greater(double arg1, double arg2, string message = null) { }
        public static void GreaterOrEqual(int arg1, int arg2, string message = null) { }
        public static void GreaterOrEqual(float arg1, float arg2, string message = null) { }
        public static void Less(float arg1, float arg2, string message = null) { }
        public static void Less(double arg1, double arg2, string message = null) { }
        public static void LessOrEqual(double arg1, double arg2, string message = null) { }
        public static void LessOrEqual(float arg1, float arg2, string message = null) { }
        public static void NotNull(object value, string message = null) { }
        public static void Null(object value, string message = null) { }
        public static void False(bool condition, string message = null) { }
        public static void Fail(string message) { }
        public static void Ignore(string message) { }
    }

    public static class StringAssert
    {
        public static void Contains(string expected, string actual, string message = null) { }
        public static void StartsWith(string expected, string actual, string message = null) { }
    }

    public static class CollectionAssert
    {
        public static void AreEqual(System.Collections.IEnumerable expected, System.Collections.IEnumerable actual) { }
    }

    public static class TestContext
    {
        public static void WriteLine(string message) { }
    }
}

namespace UnityEngine.TestTools
{
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class UnityTestAttribute : Attribute { }
}
