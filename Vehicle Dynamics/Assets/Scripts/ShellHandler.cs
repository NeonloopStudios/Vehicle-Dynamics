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

    public void MoveWheels(int i, float ang, float pos)
    {
        Vector3 tempRot = wheels[i].localEulerAngles;
        //wheels[i].localEulerAngles = tempRot + new Vector3(ang * Mathf.Rad2Deg, 0, 0);

        Vector3 tempPos = wheels[i].localPosition;
        wheels[i].localPosition = new Vector3(tempPos.x / transform.localScale.x, tempPos.y / transform.localScale.y, -pos / transform.localScale.z);
    }
}
