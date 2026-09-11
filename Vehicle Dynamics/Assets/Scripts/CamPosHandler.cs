using UnityEngine;

public static class CamPosHandler
{
    //op 0 means pos; op 1 means rot
    public static Vector3 FromCamPos(CamPos data, int op)
    {
        if (op == 0)
        {
            for(int i=0; i<3; i++)
            {
                if(data.pos[i] == "" || data.pos[i] == null) data.pos[i] = "0";
            }

            return new Vector3(float.Parse(data.pos[0]), float.Parse(data.pos[1]), float.Parse(data.pos[2]));
        }
        if (op == 1)
        {
            for(int i=0; i<3; i++)
            {
                if(data.rot[i] == "" || data.rot[i] == null) data.rot[i] = "0";
            }

            return new Vector3(float.Parse(data.rot[0]), float.Parse(data.rot[1]), float.Parse(data.rot[2]));
        }
        
        return Vector3.zero;
    }

    public static CamPos ToCamPos(Vector3 pos, Vector3 rot, int dig)
    {
        CamPos data = new CamPos();

        data.pos[0] = pos.x.ToString("F" + dig.ToString());
        data.pos[1] = pos.y.ToString("F" + dig.ToString());
        data.pos[2] = pos.z.ToString("F" + dig.ToString());

        data.rot[0] = rot.x.ToString("F" + dig.ToString());
        data.rot[1] = rot.y.ToString("F" + dig.ToString());
        data.rot[2] = rot.z.ToString("F" + dig.ToString());

        return data;
    }
}
