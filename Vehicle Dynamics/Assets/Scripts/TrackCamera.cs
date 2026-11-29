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
    bool once_dist=true;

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
            posts = OrderChildren(FindCamPosts());
            for(int i=0; i<posts.Length; i++) Debug.Log(posts[i].gameObject.name);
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
        int next = currentPostIndex+1;
        if(next >= pos.Length) next=0;

        float d_cur = Vector3.Distance(this.transform.position, pos[currentPostIndex].transform.position);
        float d_next = Vector3.Distance(this.transform.position, pos[next].transform.position);

        if(d_next < d_cur)
        {
            if(once_dist == false)
            {
                currentPostIndex = next;
                once_dist = true;
            }
        }
        else
        {
            once_dist = false;
        }

        return pos[currentPostIndex];
    }

    float AdjustFOV()
    {
        float dist = Vector3.Distance(this.transform.position, track_cam.transform.position);
        float fov_rad = 2*Mathf.Atan((initial_dist/dist) * Mathf.Tan(0.5f * initial_fov * Mathf.Deg2Rad));
        return fov_rad*Mathf.Rad2Deg;
    }

    Transform[] OrderChildren(Transform[] children)
    {
        Transform[] result = new Transform[children.Length];

        for(int i=0; i<children.Length; i++)
        {
            result[children[i].GetSiblingIndex()] = children[i];
        }

        return result;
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
        once_dist = true;
    }
}
