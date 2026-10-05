using System;
using UnityEngine;

public class ShellHandler : MonoBehaviour
{
    public Transform[] wheels = new Transform[4];
    public string vert;
    public bool rotate;
    public CamPos[] camPositions = new CamPos[1];
    public bool resizeCamPos;
    public int indexToResize; //-1 for all
    public string carForResize; //the car on which the camera pos measurements have been taken
    
    void Update()
    {
        if(Application.isPlaying && resizeCamPos)
        {
            if(indexToResize < 0)
            {
                for(int i=0; i<camPositions.Length; i++)
                {
                    ResizeCameraPos(i, carForResize);
                }
            }
            else if(indexToResize < camPositions.Length)
            {
                ResizeCameraPos(indexToResize, carForResize);
            }
            resizeCamPos = false;
        }
    }

    public void ScaleShell(Vector3 scale, Vector3 pos = new Vector3(), Vector3 rot = new Vector3(), bool justScale = false)
    {
        transform.localScale = scale;
        if(justScale) return;
        if(float.IsFinite(pos.magnitude)) transform.localPosition = pos;
        transform.localEulerAngles = rot;
    }

    public void MoveWheels(int i, float ang, float pos, float clearance, float vert_offset)
    {
        if(wheels.Length <= i || wheels[i] == null) return;
        
        if (rotate)
        {
            Vector3 tempRot = wheels[i].localEulerAngles;
            wheels[i].localEulerAngles = tempRot + new Vector3(ang * Mathf.Rad2Deg, 0, 0);
        }

        Vector3 tempPos = wheels[i].localPosition;
        Vector3 newPos = Vector3.zero;

        if (vert == "x" || vert == "-x")
        {
            newPos = new Vector3((clearance-pos+vert_offset) / transform.localScale.z, tempPos.y / transform.localScale.y, tempPos.z / transform.localScale.z);
            if(vert == "-x") newPos.x *= -1;
        }
        else if (vert == "y" || vert == "-y")
        {
            newPos = new Vector3(tempPos.x / transform.localScale.x, (clearance-pos+vert_offset) / transform.localScale.y, tempPos.z / transform.localScale.z);
            if(vert == "-y") newPos.y *= -1;
        }
        else if (vert == "z" || vert == "-z")
        {
            newPos = new Vector3(tempPos.x / transform.localScale.x, tempPos.y / transform.localScale.y, (clearance-pos+vert_offset) / transform.localScale.z);
            if(vert == "-z") newPos.z *= -1;
        }

        if(float.IsFinite(newPos.magnitude)) wheels[i].localPosition = newPos;
    }

    void ResizeCameraPos(int index, string car)
    {
        CarData data = FileHandler.LoadCar(car);
        CamPos input = camPositions[index];
        
        Vector3 pos = CamPosHandler.FromCamPos(input, 0);
        Vector3 rot = CamPosHandler.FromCamPos(input, 1);

        pos = new Vector3(pos.x / float.Parse(data.trackwidth), pos.y / float.Parse(data.height), pos.z / float.Parse(data.wheelbase));

        camPositions[index] = CamPosHandler.ToCamPos(pos, rot, 3);
    }
}
