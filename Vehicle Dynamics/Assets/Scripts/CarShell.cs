using System;
using UnityEngine;

[Serializable]
public class CarShell
{
    public string shellName;
    public Vector3 cubeScale;
    public Vector3 localPos;
    public Vector3 localRot;
    public float tireVertOffset;
    public GameObject shell;
    public TextAsset license;
    public int license_lines;
}
