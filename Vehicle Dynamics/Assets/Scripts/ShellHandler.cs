using UnityEngine;

public class ShellHandler : MonoBehaviour
{
    public Transform[] wheels = new Transform[4];

    public void ScaleShell(Vector3 scale, Vector3 pos, Vector3 rot)
    {
        transform.localScale = scale;
        transform.localPosition = pos;
        transform.localEulerAngles = rot;
    }

    public void MoveWheels(int i, float ang, float pos, string vert, bool rotate)
    {
        if (rotate)
        {
            Vector3 tempRot = wheels[i].localEulerAngles;
            wheels[i].localEulerAngles = tempRot + new Vector3(ang * Mathf.Rad2Deg, 0, 0);
        }

        Vector3 tempPos = wheels[i].localPosition;
        Vector3 newPos = Vector3.zero;

        if (vert == "x" || vert == "-x")
        {
            newPos = new Vector3(-pos / transform.localScale.z, tempPos.y / transform.localScale.y, tempPos.z / transform.localScale.z);
            if(vert == "-x") newPos.x *= -1;
        }
        else if (vert == "y" || vert == "-y")
        {
            newPos = new Vector3(tempPos.x / transform.localScale.x, -pos / transform.localScale.y, tempPos.z / transform.localScale.z);
            if(vert == "-y") newPos.y *= -1;
        }
        else if (vert == "z" || vert == "-z")
        {
            newPos = new Vector3(tempPos.x / transform.localScale.x, tempPos.y / transform.localScale.y, -pos / transform.localScale.z);
            if(vert == "-z") newPos.z *= -1;
        }

        wheels[i].localPosition = newPos;
    }
}
