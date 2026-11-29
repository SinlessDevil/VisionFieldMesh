using System;
using System.Collections.Generic;
using System.Reflection;

namespace Tests.EditMode
{
    public static class TestReflection
    {
        private const BindingFlags InstanceFlags =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        public static T GetField<T>(object target, string name) => (T)FindField(target.GetType(), name).GetValue(target);

        public static void SetField(object target, string name, object value) =>
            FindField(target.GetType(), name).SetValue(target, value);

        public static bool HasField(Type type, string name) => TryFindField(type, name) != null;

        public static object Invoke(object target, string name, params object[] args)
        {
            for (Type type = target.GetType(); type != null; type = type.BaseType)
            {
                MethodInfo method = type.GetMethod(name, InstanceFlags);
                if (method != null)
                    return method.Invoke(target, args);
            }

            throw new MissingMethodException(target.GetType().Name, name);
        }

        public static IEnumerable<FieldInfo> GetAllInstanceFields(Type type)
        {
            for (Type current = type; current != null && current != typeof(UnityEngine.MonoBehaviour); current = current.BaseType)
            {
                foreach (FieldInfo field in current.GetFields(InstanceFlags))
                    yield return field;
            }
        }

        private static FieldInfo FindField(Type type, string name) =>
            TryFindField(type, name) ?? throw new MissingFieldException(type.Name, name);

        private static FieldInfo TryFindField(Type type, string name)
        {
            for (Type current = type; current != null; current = current.BaseType)
            {
                FieldInfo field = current.GetField(name, InstanceFlags);
                if (field != null)
                    return field;
            }

            return null;
        }
    }
}
