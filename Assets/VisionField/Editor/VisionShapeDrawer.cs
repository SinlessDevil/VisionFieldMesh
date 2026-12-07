using System;
using System.Linq;
using SinlessDevil.Vision.Shapes;
using UnityEditor;
using UnityEngine;

namespace SinlessDevil.Vision.EditorTools
{
    /// <summary>
    /// Draws a <c>[SerializeReference]</c> <see cref="VisionShape"/> as a shape-type dropdown followed by the
    /// selected shape's parameters. Every non-abstract <see cref="VisionShape"/> subclass appears automatically.
    /// </summary>
    [CustomPropertyDrawer(typeof(VisionShape), true)]
    public class VisionShapeDrawer : PropertyDrawer
    {
        private static readonly Type[] ShapeTypes = TypeCache.GetTypesDerivedFrom<VisionShape>()
            .Where(type => !type.IsAbstract && type.GetConstructor(Type.EmptyTypes) != null)
            .OrderBy(type => type.Name)
            .ToArray();

        private static readonly GUIContent[] ShapeNames = ShapeTypes
            .Select(type => new GUIContent(ObjectNames.NicifyVariableName(type.Name)))
            .ToArray();

        private static float Line => EditorGUIUtility.singleLineHeight;

        private static float Spacing => EditorGUIUtility.standardVerticalSpacing;

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            float height = Line;
            ForEachChild(property, child => height += Spacing + EditorGUI.GetPropertyHeight(child, true));
            return height;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            Rect row = new(position.x, position.y, position.width, Line);
            int current = Array.FindIndex(ShapeTypes, type => property.managedReferenceFullTypename == TypeName(type));
            int selected = EditorGUI.Popup(row, new GUIContent("Shape"), current, ShapeNames);
            if (selected != current && selected >= 0)
                property.managedReferenceValue = Activator.CreateInstance(ShapeTypes[selected]);

            EditorGUI.indentLevel++;
            ForEachChild(property, child =>
            {
                float height = EditorGUI.GetPropertyHeight(child, true);
                row = new Rect(position.x, row.yMax + Spacing, position.width, height);
                EditorGUI.PropertyField(row, child, true);
            });
            EditorGUI.indentLevel--;

            EditorGUI.EndProperty();
        }

        // Unity's managedReferenceFullTypename is "<assembly> <full type name>".
        private static string TypeName(Type type) => $"{type.Assembly.GetName().Name} {type.FullName}";

        private static void ForEachChild(SerializedProperty property, Action<SerializedProperty> action)
        {
            if (property.managedReferenceValue == null)
                return;

            SerializedProperty child = property.Copy();
            SerializedProperty end = property.GetEndProperty();
            if (!child.NextVisible(true))
                return;

            while (!SerializedProperty.EqualContents(child, end))
            {
                action(child);
                if (!child.NextVisible(false))
                    return;
            }
        }
    }
}
