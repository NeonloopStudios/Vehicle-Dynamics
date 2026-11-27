using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.InputSystem;
using System.Runtime.ExceptionServices;

public class TrackCamera : MonoBehaviour
{
    public float initial_dist;
    public float initial_fov;
    public GameObject track_cam;
    public GameObject viewer;

    GameObject circuit;
    int postCount;
    int currentPostIndex;
    Transform[] posts;
    bool secure;
    bool once_sec;
    bool once_unsec=true;

    InputAction ToggleCam;

    void Start()
    {
        ToggleCam = this.GetComponent<VehicleDynamics>().playerInput.FindActionMap("Vehicle").FindAction("ToggleTrackCam");
        viewer.SetActive(false);
    }

    void Update()
    {
        bool viewerActiveSelf = viewer.activeSelf;
        viewer.SetActive(false);
        if(this.GetComponent<VehicleDynamics>().editorMode) return;

        if (secure)
        {
            track_cam.transform.parent = this.transform;
            if (once_sec)
            {
                once_sec=false;
                this.GetComponent<VehicleDynamics>().ContinueChangeTrack();
            }
            return;
        }
        
        circuit = this.GetComponent<VehicleDynamics>().circuit_obj;
        if(circuit==null) return;
        if (once_unsec)
        {
            once_unsec=false;
            posts = FindCamPosts();
        }
        
        if(posts==null) return;
        Transform closest = ClosestCam(posts);
        track_cam.transform.parent = closest;
        track_cam.transform.localPosition = Vector3.zero;
        track_cam.GetComponent<Camera>().fieldOfView = AdjustFOV();
        viewer.SetActive(viewerActiveSelf);

        if (ToggleCam.WasPressedThisFrame())
        {
            viewer.SetActive(!viewer.activeSelf);
        }
    }

    Transform[] FindCamPosts()
    {
        Transform main = circuit.transform.Find("CameraPosts");
        if(main==null || main.childCount==0) return null;
        postCount = main.childCount;

        Transform[] returns = new Transform[postCount];
        for(int i=0; i<postCount; i++)
        {
            returns[i] = main.GetChild(i);
        }

        return returns;
    }

    Transform ClosestCam(Transform[] pos)
    {
        Vector2 minDist = Vector2.zero;
        int first = currentPostIndex;
        int last = currentPostIndex+1;
        if(last >= pos.Length)
        {
            float dist_cur = Vector3.Distance(this.transform.position, pos[pos.Length-1].transform.position);
            float dist_next = Vector3.Distance(this.transform.position, pos[0].transform.position);
            if(dist_next<=dist_cur) currentPostIndex = 0;
        }
        else
        {
            for(int i=first; i<last+1; i++)
            {
                float dist = Vector3.Distance(this.transform.position, pos[i].transform.position);
                if(i==first || dist < minDist.y)
                {
                    minDist = new Vector2(i, dist);
                }
            }

            currentPostIndex = (int)minDist.x;
        }

        return pos[currentPostIndex];
    }

    float AdjustFOV()
    {
        float dist = Vector3.Distance(this.transform.position, track_cam.transform.position);
        float fov_rad = 2*Mathf.Atan((initial_dist/dist) * Mathf.Tan(0.5f * initial_fov * Mathf.Deg2Rad));
        return fov_rad*Mathf.Rad2Deg;
    }

    public void SecureCam()
    {
        secure = true;
        once_sec = true;
        currentPostIndex = 0;
    }

    public void UnsecureCam()
    {
        secure = false;
        once_unsec = true;
    }
}
