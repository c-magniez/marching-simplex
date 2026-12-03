using UnityEngine;
using UnityEditor;

[CustomEditor(typeof(Polygonizer))]
public class PolygonizerEditor : Editor
{
    Polygonizer polygonizer;

    private void OnEnable()
    {
        polygonizer = (Polygonizer)target;
    }

    public override void OnInspectorGUI()
    {
        base.OnInspectorGUI();

        if(GUILayout.Button("Run"))
        {
            polygonizer.Run();
        }
    }
}
