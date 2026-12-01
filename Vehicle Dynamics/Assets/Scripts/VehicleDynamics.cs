using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using System;
using System.Text;

[System.Serializable]
public class Surface
{
    public string name;
    public float B; //stiffness
    public float C; //shape; value is for the lateral force, for the longitudinal force it is multiplied by a coeff
    public float D;
    public float E;
    public float baseVol_tire;
    public float volMultiplier_tire;
    public float basePitch_tire;
    public float pitchMultiplier_tire;
    public AudioClip tire_noise;
}

[System.Serializable]
public class Circuit
{
    public string name;
    public GameObject obj;
    public TextAsset license;
    public int license_lines;
}

public class VehicleDynamics : MonoBehaviour
{
    //Coordinates (and their 0 point): Z is forward (mid wheelbase), X is right (centerline), Y is up (road surface, when static loaded)

    [Header("Universal")]
    public bool debug_mode;
    public float g; //gravitational acceleration
    public float ToKph; //from m/s to km/h
    public float ToKw; //from hp to kW
    public float airDensity;
    public bool keyboardInput;
    public AnimationCurve sensitivity;
    public AnimationCurve sensitivity_trigger;
    float ToRpm = 60 / (2 * Mathf.PI);
    public bool saveCar;
    public string carToLoad;
    public bool loadCar;
    public bool resetTimes;
    public bool editorMode;
    public Circuit[] circuits;

    [Header("Chassis & Mass")]
    public string carName;
    public float wheelbase; //in m
    public float trackwidth; //in m
    public float height; //in m
    public float sprungMass; //in kg
    public Vector3 COG;
    public float maxSteerAngle; //deg
    public float steerSpeed; //deg per second, for keyboard input
    public float steerSpeedNerf; //removed deg per second as car speed increases, up to a limit
    public float steerMaxNerf; //removed deg of max steer angle as car speed increases, up to a limit
    public CarShell[] shells;
    public string shellName;

    [Header("Tire")]
    public float tireDiam;
    public float tire_k; //the radial stiffness of the tire in N/m
    public float tire_damp; //the damping coefficient of the tire in N/(m/s)
    public float rolling_resistance;
    [Range(0,1)] public float track_tire;
    public Surface[] surfaces;
    public int surfaceNr;
    public Vector3 surfaceInterp; //x is index of 1st surface; y is index of 2nd surface; z is interpolate amount
    [Range(0,1)] public float base_tire_groove;
    [Range(-1,1)] public float extra_tire_groove;
    public float nrOfTireRays;
    public Vector2 tireRayCount; //x is lines in trackwidth direction; y is rays per line
    public float tireRaySpread; //max spread of lines in deg
    public float tireWidthFrac; //width of the tire model as a fraction of the tire radius
    
    [Header("Suspension")]
    public float clearance; //at static loaded conditions, in m
    public float ackermann_percent;
    public bool unsprungFrame; //if true the vehicle's wheels are connected directly to the frame
    public float wheelMass; //tire and upright assembly
    public float[] fq; //first front axle then rear axle; target ride frequencies
    public float rollGradient; //degrees of body roll per lateral G
    public float[] extra_ARB; //fraction
    [Range(0,1)] public float antiDive;
    [Range(0,1)] public float antiLift;
    [Range(0,1)] public float ratioDamp_c; //compression
    [Range(0,1)] public float ratioDamp_r; //rebound

    [Header("Engine & Braking")]
    public bool is_EV;
    public float shaftpower; //in kW
    public float rated_rpm; //the rated rpm of the electric motor; leave blank for ICE
    public AnimationCurve PowerCurve; //hp by rpm; for ICE
    public float redline_rpm; //for ICE in rpm; leave blank for EV
    public float idle_rpm;
    public float engine_inertia; //in SI units
    public float engine_friction; //as a fraction of the torque at max shaftpower and redline rpm
    public float finalDrive; //for each turn of the wheels how many times does the gearbox shaft turn
    public float reverseRatio;
    public float[] gearRatio; //value with index zero doesn't matter as it correlates with neutral; for each turn of the gearbox shaft how many times does the engine turn
    public float shift_speed; //in s
    public bool autoshift;
    public driveType drive;
    public bool lockDifferential;
    public float brakeTarget_g; //maximum braking g-force
    [Range(0,1)] public float brakeBias_f; //front, fraction

    [Header("Aerodynamics")]
    public float cd;
    public float ratio_LD; //negative for downforce
    public float frontalAreaOverride; //override the normal calculations, in m^2
    [Range(0,1)] public float aeroBalance_f; //front, fraction
    public float[] aero_sensitivity;

    [Header("SFX & VFX")]
    public float sfx_volume;
    public AnimationCurve tire_audio_sens;
    public float tire_threshold;
    public Vector2 camMoveCoeff; //x is for wheelbase direction, y is for height direction
    public Vector4[] engineGain; //x is base volume; y is volume gain; z is base pitch; w is pitch gain
    public Vector4 gearGain; //for EVs it is engine gain
    public float base_wheel_offset;
    public bool bounce_mode;
    
    [Header("References")]
    public Rigidbody rb;
    public BoxCollider col;
    public GameObject cogShow;
    public GameObject faShow;
    public GameObject raShow;
    public GameObject floor;
    public InputActionAsset playerInput;
    public GameObject cam;
    public GameObject[] tireSound;
    public AudioSource windSound;
    public AudioSource[] engineSound;
    public AudioSource gearSound;
    public GameObject UI_canvas;
    public TMP_Text basicText;
    public Image[] tireImg = new Image[4];
    public TMP_Text speedText;
    public TMP_Text gearText;
    public TMP_Text rpmText;
    public Slider rpmSlider;
    public Slider throttleSlider;
    public Slider brakeSlider;
    public GameObject[] tireDirImg = new GameObject[2];
    public GameObject gBall;
    public TMP_Text gText;
    public TMP_Text lapText;
    public TMP_Text pbText;
    public TMP_Text lapConditionText;
    public TMP_Text[] infoText = new TMP_Text[2];
    public RectTransform indicator;
    public GameObject infoPanelObj;
    public GameObject upPanelObj;
    public GameObject pauseMenu;
    public ParticleSystem[] tireFumes;
    public Transform[] base_wheels = new Transform[4];
    public TextAsset base_wheels_license;
    public GameObject track_license;

    //PRIVATE
    Vector3 FA; //front axle
    Vector3 RA; //rear axle
    float weightFrac; //fraction of weight on front axle, static loaded
    float[] weightDis = new float[2]; //the static loaded weight per tire; first front axle then rear axle
    [HideInInspector] public float[] wheelRate = new float[2]; //in N/m
    float[] restPos = new float[2]; //the unloaded vertical position of the tire centers wrt (0,0,0)
    //Tires: 0 is front left, 1 is front right, 2 is rear left, 3 is rear right; even is left, odd is right
    float[] tirePos = new float[4]; //current tire vertical positions
    float[] tireVel = new float[4]; //current tire vertical velocities
    float[] tireForce = new float[4]; //current vertical force on the tire
    Vector3[] contactForce = new Vector3[4]; //the contact force between the tire and the ground
    Vector3[] tireFwd = new Vector3[4]; //current forward direction of the tire, in world coordinates
    Vector3[] prevCtrPos = new Vector3[4]; //previous world position of the tire center
    Vector3[] ctrVel = new Vector3[4]; //world velocity of the tire center
    int[] ctrVel_sign = new int[4];
    [HideInInspector] public float[] ARB_k = new float[2]; //front and rear ARB stiffness in N/m
    Vector3 localVel = Vector3.zero;
    Vector3 prevLocalVel = Vector3.zero;
    Vector3 linearAccel = Vector3.zero; //braking is negative in z, in local coordinates
    Vector3 prevGlobalVel = Vector3.zero;
    Vector3 trueAccel = Vector3.zero; //braking is negative in z
    float[] damp_c = new float[2]; //damping rate in compression, in N/(m/s)
    float[] damp_r = new float[2]; //damping rate in rebound, in N/(m/s)
    float[] slipAngle = new float[4]; //in rad
    float[] slipRatio = new float[4];
    float[] wheelTorque = new float[4];
    float[] wheelSpeed = new float[4];
    float steerAngle; //deg; positive is right
    float[] splitSteerAngle = new float[2];
    float[] prev_vel_ang = new float[4]; //the previous angular velocity of each tire
    [Range(0,1)] float throttle;
    [Range(0,1)] float brake;
    bool handbrake;
    float[] wheelAng = new float[4];
    float brakeBias_r;
    float aeroBalance_r;
    int gear; //-1 for reverse, 0 for neutral
    float[] engineSpeed = new float[7]; //index 4 is eng spd from wheels; index 5 is final chosen eng spd; index 6 is eng spd from car velocity
    int not_stat;
    float[] gripScaling = new float[4]; //for the finite grip circle
    int saveGear;
    bool engineOn = false;
    Vector2 rideHeight; //first front and then rear
    GameObject currentShell;
    float optimalRPM;
    float shift_t;
    float autoshift_t;
    int camIndex;
    int shellNr;
    int tireDisplayMode; //0 for grip
    float UI_timer;
    float lap_timer;
    float thisLap = -1;
    float[] prevLap = new float[2];
    bool midway_lap;
    CamPos[] camPos;
    string circuit_name;
    int circuit_nr;
    [HideInInspector] public GameObject circuit_obj;
    int circuit_change = 0;
    Vector3Int infoIndex; //x is tab; y is row; z is 0 when the panel is closed and 1 when open
    Vector2Int infoMax; //x is max number of tabs; y is max number of rows per tab (including tab)
    CarData savedData;
    bool physicsUpdate;
    float physicsUpdateTimer=float.NaN;

    //PID Force
    [Header("PID Force")]
    public float[] kp;
    public float[] ki;
    public float[] kd;
    Vector3[] integral = new Vector3[2];
    Vector3[] prevError = new Vector3[2];
    Vector2 bounce_angle = new Vector2(-1, 1);

    //Input Actions
    InputAction W;
    InputAction S;
    InputAction A;
    InputAction D;
    InputAction Steer;
    InputAction Accel;
    InputAction Brake;
    InputAction Upshift;
    InputAction Downshift;
    InputAction Handbrake;
    InputAction PanelUp;
    InputAction OpenPanel;
    InputAction NextCam;
    InputAction PrevCam;
    InputAction Ignition;
    InputAction Back;

    void Awake(){
        FileHandler.CreateDirectory();

        W = playerInput.FindActionMap("Vehicle").FindAction("W");
        S = playerInput.FindActionMap("Vehicle").FindAction("S");
        A = playerInput.FindActionMap("Vehicle").FindAction("A");
        D = playerInput.FindActionMap("Vehicle").FindAction("D");
        Steer = playerInput.FindActionMap("Vehicle").FindAction("Steer");
        Accel = playerInput.FindActionMap("Vehicle").FindAction("Accel");
        Brake = playerInput.FindActionMap("Vehicle").FindAction("Brake");
        Upshift = playerInput.FindActionMap("Vehicle").FindAction("Upshift");
        Downshift = playerInput.FindActionMap("Vehicle").FindAction("Downshift");
        Handbrake = playerInput.FindActionMap("Vehicle").FindAction("Handbrake");
        PanelUp = playerInput.FindActionMap("Vehicle").FindAction("PanelUp");
        OpenPanel = playerInput.FindActionMap("Vehicle").FindAction("OpenPanel");
        NextCam = playerInput.FindActionMap("Vehicle").FindAction("NextCam");
        PrevCam = playerInput.FindActionMap("Vehicle").FindAction("PrevCam");
        Ignition = playerInput.FindActionMap("Vehicle").FindAction("Ignition");
        Back = playerInput.FindActionMap("Vehicle").FindAction("Back");
    }

    void Start()
    {   
        pauseMenu.SetActive(false);
        physicsUpdate = true;
        if(!editorMode){
            string load = (EditorScript.loadCarOnStart != null && EditorScript.loadCarOnStart != "") ? EditorScript.loadCarOnStart : carToLoad;
            FromCarData(load);
        }
        if(!editorMode) ChangeTrack("imola");
    }

    void Update()
    {
        Physics.gravity = new Vector3(0f, -g, 0f); 
        if(!editorMode) InputControls();
        if (physicsUpdateTimer != float.NaN)
        {
            if(physicsUpdateTimer > 0) physicsUpdateTimer -= Time.deltaTime;
            else
            {
                physicsUpdate = true;
                physicsUpdateTimer = float.NaN;
            }
        }

        //Values which don't require fixedDeltaTime to update
        UpdateValues();

        //Sound and Visual Effects
        sfx_volume = ExpVol(Mathf.Clamp01((float)PlayerPrefs.GetInt("SFX Volume", 50) / 100));
        if(!editorMode) SoundEffects();
        VisualEffects();

        if (saveCar && !editorMode)
        {
            ToCarData();
            saveCar = false;
        }
        if(loadCar && !editorMode)
        {
            FromCarData(carToLoad);
            loadCar = false;
        }

        //Autoshifter
        if(autoshift) Autoshifter();

        //Camera position
        if (!editorMode)
        {
            cam.SetActive(true);
            if(physicsUpdate) CameraPositioner();
        }
        else
        {
            cam.SetActive(false);
        }

        //UI
        if (!editorMode)
        {
            UI_canvas.SetActive(true);

            if(UI_timer < 0)
            {
                UI_manager();
                UI_timer = 0.13f;
            }
            else
            {
                UI_timer -= Time.deltaTime;
            }
            ContinuousUI();
        }
        else
        {
            UI_canvas.SetActive(false);
        }

        //Lap Timer
        if(thisLap >= 0) thisLap += Time.deltaTime;
        if(lap_timer < 0)
        {
            LapTimer();
            lap_timer = 0.035f;
        }
        else
        {
            lap_timer -= Time.deltaTime;
        }

        BounceProtocol(bounce_mode, 10f);

        //Debug.Log((localVel.magnitude * ToKph).ToString("F1") + " km/h   " + (trueAccel.magnitude / g).ToString("F2") + " g   " + gear + "gr   " + (engineSpeed[5] * ToRpm).ToString("F2") + " rpm   hb: " + handbrake + "   b: " + brake.ToString("F2")); //+ steerAngle.ToString("F2") + "   t: " + throttle.ToString("F2") + "   b: " + brake.ToString("F2"));
        //Debug.Log(OptimalSlip(surfaceNr, track_tire));
    }

    void OnValidate()
    {
        if(debug_mode) VehicleSetUp();
    }

    void FixedUpdate()
    {   
        //Track change
        if (circuit_change != 0)
        {
            physicsUpdate = false;
            int nr = circuit_nr + circuit_change;
            nr = (nr < circuits.Length) ? nr : 0;
            nr = (nr >= 0) ? nr : circuits.Length - 1;
            ChangeTrack(circuits[nr].name);
            circuit_change = 0;
        }
        
        if (physicsUpdate)
        {
            rb.isKinematic = false;
        }
        else
        {
            if(!rb.isKinematic) rb.linearVelocity = Vector3.zero;
            if(!rb.isKinematic) rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
            return;
        }

        //Find velocity, acceleration, and other values
        Instruments();
        
        //Solve the positions, velocities, and forces on each tire
        for(int i=0; i<4; i++)
        {
            if(!physicsUpdate) break;
            
            //Steer the front tires
            if(i<2)
            {
                tireFwd[i] = SteerSolver(i);
            }
            else
            {
                tireFwd[i] = transform.forward;
            }
            
            //Solve the suspension forces
            Vector3 tireCtr;
            Vector3 res = SuspensionSolver(i, out tireCtr);
            tirePos[i] = res.x;
            tireVel[i] = res.y;
            tireForce[i] = Mathf.Clamp(res.z, -sprungMass * g, sprungMass * g);

            rb.AddForceAtPosition(NormalV3(-tireForce[i] * transform.up), tireCtr);

            //Find the slip angle and slip ratio
            slipAngle[i] = Mathf.Lerp(slipAngle[i], SlipAngle(i, tireCtr, tireFwd[i]), 0.8f);
            slipRatio[i] = Mathf.Lerp(slipRatio[i], SlipRatio(i), 0.8f);
        }

        //Keep car stationary
        if(not_stat == 0 && physicsUpdate)
        {
            rb.AddForce(PID_Force(Vector3.zero));
            rb.AddTorque(PID_Torque(Vector3.zero), ForceMode.Acceleration);
        }
        else
        {
            not_stat = 0;
            integral[0] = Vector3.zero;
            integral[1] = Vector3.zero;
            prevError[0] = Vector3.zero;
            prevError[1] = Vector3.zero;
        }

        //Add aerodynamic loads
        rideHeight.x = (tirePos[0] + tirePos[1]) / 2;
        rideHeight.y = (tirePos[2] + tirePos[3]) / 2;
        if(physicsUpdate) rb.AddForceAtPosition(NormalV3(AeroLoads(aeroBalance_f, rideHeight.x, 0)), transform.TransformPoint(FA));
        if(physicsUpdate) rb.AddForceAtPosition(NormalV3(AeroLoads(aeroBalance_r, rideHeight.y, 1)), transform.TransformPoint(RA));

        //Freeze laterally in editor mode
        if (editorMode)
        {
            float y = transform.position.y;
            if(!float.IsNormal(y)) y = 1;
            transform.position = new Vector3(0, y, 0);
            transform.rotation = Quaternion.Euler(0, 0, 0);
        }

        //Debug.Log(ctrVel[2].magnitude * ctrVel_sign[2] + "   " + wheelSpeed[2] + "   " + slipRatio[2] + "   " + wheelTorque[2] + "   " + (contactForce[2].z * tireDiam * 0.5f));
    }

    Vector3 NormalV3(Vector3 v)
    {
        if(!float.IsNormal(v.x)) v.x = 0f;
        if(!float.IsNormal(v.y)) v.y = 0f;
        if(!float.IsNormal(v.z)) v.z = 0f;

        return v;
    }

    void VehicleSetUp()
    {
        //Set mass
        rb.mass = sprungMass;
        rb.centerOfMass = COG;
        cogShow.transform.localPosition = rb.centerOfMass;

        //Set axles and floor
        FA = new Vector3(0f, clearance, wheelbase/2);
        RA = new Vector3(0f, clearance, -wheelbase/2);
        faShow.transform.localPosition = FA;
        raShow.transform.localPosition = RA;
        floor.transform.localPosition = new Vector3(0f, clearance, 0f);
        faShow.transform.localScale = new Vector3(trackwidth, faShow.transform.localScale.y, faShow.transform.localScale.z);
        raShow.transform.localScale = new Vector3(trackwidth, raShow.transform.localScale.y, raShow.transform.localScale.z);
        floor.transform.localScale = new Vector3(trackwidth, floor.transform.localScale.y, wheelbase);
        
        //Set weight distribution
        weightFrac = (wheelbase/2 + COG.z) / wheelbase;
        weightDis[0] = weightFrac * sprungMass * 0.5f;
        weightDis[1] = (1-weightFrac) * sprungMass * 0.5f;

        //Set collider
        col.center = new Vector3(0, (height+clearance)/2, 0);
        col.size = new Vector3(trackwidth, height - clearance, 1.2f * wheelbase);

        //Set wheel rates
        wheelRate[0] = weightDis[0] * Mathf.Pow(2 * Mathf.PI * fq[0], 2);
        wheelRate[1] = weightDis[1] * Mathf.Pow(2 * Mathf.PI * fq[1], 2);

        //Set tire unloaded positions
        restPos[0] = tireDiam/2 - (weightDis[0] * g) / wheelRate[0] - (weightDis[0] * g) / (tire_k / 2);
        restPos[1] = tireDiam/2 - (weightDis[1] * g) / wheelRate[1] - (weightDis[1] * g) / (tire_k / 2);

        //Find target roll stiffness
        float convertedRollGradient = rollGradient * Mathf.PI / (180 * g); //in rad / (m/s^2)
        float dist_roll_axis_CG = COG.y - clearance; //we assume the roll axis to be on the lower wishbone, i.e. as low as possible
        float target_roll_k = sprungMass * dist_roll_axis_CG / convertedRollGradient;

        //Find suspension-tire roll stiffness
        float[] suspension_roll_k = new float[2];
        for(int i=0; i<2; i++)
        {
            suspension_roll_k[i] = 0.5f * wheelRate[i] * Mathf.Pow(trackwidth, 2); //in Nm/rad
        }
        float tire_roll_k = 0.5f * tire_k * Mathf.Pow(trackwidth, 2); //in Nm/rad
        float[] st_roll_k = new float[3]; //suspension and tire roll k combined as springs in series
        for(int i=0; i<2; i++)
        {
            st_roll_k[i] = Mathf.Pow(1 / suspension_roll_k[i] + 1 / tire_roll_k, -1); //in Nm/rad
            st_roll_k[2] += st_roll_k[i];
        }

        //Find required ARB stiffness
        float[] ARB_roll_k = new float[3]; //in Nm/rad
        ARB_roll_k[2] = target_roll_k - st_roll_k[2];
        if(ARB_roll_k[2] < 0) ARB_roll_k[2] = 0;
        for(int i=0; i<2; i++)
        {
            ARB_roll_k[i] = ARB_roll_k[2] * (st_roll_k[i] / st_roll_k[2]);
            ARB_k[i] = 2 * ARB_roll_k[i] / Mathf.Pow(trackwidth, 2);
            ARB_k[i] *= 1 + extra_ARB[i];
        }

        //Find damping rate
        float[] crt_damp = new float[2]; //critical damping rate per wheel (the same for the wheels on an axle), in N/(m/s)
        for(int i=0; i<2; i++)
        {
            crt_damp[i] = 2 * Mathf.Sqrt(wheelRate[i] * weightDis[i]);
            damp_c[i] = crt_damp[i] * ratioDamp_c;
            damp_r[i] = crt_damp[i] * ratioDamp_r;
        }

        //Brake Bias and Aero Balance
        brakeBias_r = 1 - brakeBias_f;
        aeroBalance_r = 1 - aeroBalance_f;

        //Find optimal RPM
        Vector2 best = Vector2.zero; //x is rpm, y is power
        for(int i=0; i<100; i++)
        {
            float test = PowerCurve.Evaluate((float)i / 100);
            if(best.y < test)
            {
                best.y = test;
                best.x = ((float)i / 100) * redline_rpm;
            }
        }
        optimalRPM = best.x;

        //Instantiate and scale shell
        if(Application.isPlaying) ShellScaler();

        //Camera Positions from shell
        CamPos[] tempCamPos = shells[shellNr].shell.GetComponent<ShellHandler>().camPositions;

        if(shellName == "")
        {
            tempCamPos = new CamPos[2];
            tempCamPos[0] = new CamPos();
            tempCamPos[0].pos[0] = "0";
            tempCamPos[0].pos[1] = "1.3";
            tempCamPos[0].pos[2] = "-1.5";
            tempCamPos[0].rot[0] = "10";
            tempCamPos[0].rot[1] = "0";
            tempCamPos[0].rot[2] = "0";

            tempCamPos[1] = new CamPos();
            tempCamPos[1].pos[0] = "0";
            tempCamPos[1].pos[1] = "0.82";
            tempCamPos[1].pos[2] = "-0.2";
            tempCamPos[1].rot[0] = "0";
            tempCamPos[1].rot[1] = "0";
            tempCamPos[1].rot[2] = "0";
        }
        
        if(tempCamPos.Length-1 < camIndex) camIndex = 0;
        camPos = new CamPos[tempCamPos.Length];
        for(int i=0; i<tempCamPos.Length; i++)
        {
            Vector3 pos = CamPosHandler.FromCamPos(tempCamPos[i], 0);
            Vector3 rot = CamPosHandler.FromCamPos(tempCamPos[i], 1);

            pos = new Vector3(pos.x * trackwidth, pos.y * height, pos.z * wheelbase);

            camPos[i] = CamPosHandler.ToCamPos(pos, rot, 3);
        }

        //Set privates
        gear = gearRatio.Length - 1;
        if(localVel.magnitude < 5 || is_EV){
            engineOn = false;
            gear = 0;
        }
        for(int i=0; i<4; i++)
        {
            wheelSpeed[i] = 0;
            wheelTorque[i] = 0;
            tireForce[i] = 0;
            tireFwd[i] = transform.forward;
        }
        tirePos[0] = restPos[0];
        tirePos[1] = restPos[0];
        tirePos[2] = restPos[1];
        tirePos[3] = restPos[1];
        for(int i=0; i<engineSound.Length; i++)
        {
            engineSound[i].volume = 0;
        }
        gearSound.volume = 0;
        if(base_tire_groove + extra_tire_groove > 1)
        {
            extra_tire_groove = 1 - base_tire_groove;
        }
        else if(base_tire_groove + extra_tire_groove < 0)
        {
            extra_tire_groove = 0;
        }

        //Set position in editor
        if (editorMode)
        {
            transform.position = NormalV3(new Vector3(0, 0.2f * COG.y, 0));
            transform.rotation = Quaternion.Euler(0, 0, 0);
            GameObject.Find("Editor Canvas").GetComponent<EditorScript>().UpdateEditorInfo();

            CarData tempData = savedData;
            tempData.loaderIgnore = true;
            FileHandler.SaveCar(tempData, "temp_car");
        }
        physicsUpdateTimer = 5*Time.fixedDeltaTime;
    }

    void Instruments()
    {
        //Local velocity and acceleration
        localVel = transform.InverseTransformDirection(rb.linearVelocity);
        linearAccel = Vector3.Lerp(linearAccel, (localVel - prevLocalVel) / Time.fixedDeltaTime, 0.03f);
        prevLocalVel = localVel;

        //Local angular acceleration
        trueAccel = Vector3.Lerp(trueAccel, transform.InverseTransformDirection(rb.linearVelocity - prevGlobalVel) / Time.fixedDeltaTime, 0.03f);
        prevGlobalVel = rb.linearVelocity;
    }

    void UpdateValues()
    {
        //Engine speeds in gear, calculated from wheel spin
        for(int i=0; i<4; i++)
        {
            if (engineOn)
            {
                engineSpeed[i] = Mathf.Lerp(engineSpeed[i], EngineSpeed(wheelSpeed[i]), 0.05f);
            }
            else
            {
                engineSpeed[i] = Mathf.Lerp(engineSpeed[i], 0, 0.5f);
            }
        }

        //Choose correct engine speed
        engineSpeed[6] = EngineSpeed(localVel.z / (tireDiam * 0.5f));
        if (engineOn && (gear!=0 || is_EV))
        {
            engineSpeed[5] = (brake > 0.2f) ? engineSpeed[6] : engineSpeed[4];
        }
        else
        {
            engineSpeed[5] = Mathf.Lerp(engineSpeed[5], 0, 0.02f);
            if(engineSpeed[5] < 0.02f * idle_rpm / ToRpm) engineSpeed[5] = 0;
        }

        //Neutral revving
        if (!is_EV && gear == 0 && engineOn)
        {
            float redline_spd = redline_rpm / ToRpm;
            float eval = engineSpeed[5] / redline_spd;
            if(engineSpeed[5] < idle_rpm / ToRpm) engineSpeed[5] = Mathf.Lerp(engineSpeed[5], 1.01f * idle_rpm / ToRpm, 0.2f);
            float rev_tor = throttle * shaftpower * 1000 * PowerCurve.Evaluate(eval) / engineSpeed[5];
            if(engineSpeed[5] > redline_spd) rev_tor = 0;

            float tor_red = shaftpower * PowerCurve.Evaluate(1) * 1000 / redline_spd;
            float eng_br = engine_friction * tor_red * eval;

            float torque = rev_tor - eng_br;
            float accel = torque / engine_inertia;

            engineSpeed[5] = engineSpeed[5] + accel * Time.deltaTime;
        }
    }

    Vector3 SuspensionSolver(int i, out Vector3 tireCtr)
    {
        float pos = 0;
        float vel = 0;
        float force = 0;

        int axle = (i<2) ? 0 : 1;

        //Get tire force
        contactForce[i] = ContactSolver(i, out tireCtr);

        //Get basic spring force
        float springForce = (restPos[axle] - tirePos[i]) * wheelRate[axle];

        //Get anti-dive/lift force (essentially make the springs appear stiffer in dive/lift)
        float transferredWeight = (sprungMass * linearAccel.z * COG.y) / wheelbase;
        float antiForce = (i<2) ? antiDive * transferredWeight : -antiLift * transferredWeight;

        //Get ARB force
        float oppositePos = (i%2==0) ? tirePos[i+1] : tirePos[i-1]; //position of the opposite tire on the same axle
        float bar_k = ARB_k[axle];
        float barForce = (oppositePos - tirePos[i]) * bar_k;

        //Get damper force
        float damp_k = (tirePos[i] > restPos[axle]) ? damp_c[axle] : damp_r[axle];
        float damperForce = -tireVel[i] * damp_k;

        //Predict tire movement
        force = contactForce[i].y - (wheelMass * g) + springForce + antiForce + barForce + damperForce; //positive up
        float accel = force / wheelMass;
        float dt = Time.fixedDeltaTime;
        vel = tireVel[i] + accel * dt;
        pos = tirePos[i] + vel * dt;

        if(unsprungFrame) return NormalV3(new Vector3(tireDiam/2, 0, -contactForce[i].y));
        
        return NormalV3(new Vector3(pos, vel, springForce + antiForce + barForce + damperForce));
    }

    Vector3 ContactSolver(int i, out Vector3 origin) //between tire and ground
    {
        Vector3 force = Vector3.zero; //using the same coordinate system

        Vector3 localOrigin = (i<2) ? new Vector3(0, tirePos[i], FA.z) : new Vector3(0, tirePos[i], RA.z);
        localOrigin = (i%2==0) ? new Vector3(-trackwidth/2, localOrigin.y, localOrigin.z) : new Vector3(trackwidth/2, localOrigin.y, localOrigin.z);
        origin = transform.TransformPoint(localOrigin);

        DrawWheels(i, origin);

        for(int j=0; j<tireRayCount.x; j++)
        {
            float angle = 0.5f*MathF.PI + tireRaySpread * Mathf.Deg2Rad * (j - (tireRayCount.x-1)/2) / (tireRayCount.x-1); //in rad
            Vector3 direction = (-transform.up * Mathf.Sin(angle) + tireFwd[i] * Mathf.Cos(angle)).normalized;

            Color col = (gripScaling[i] > 1) ? Color.yellow : Color.green;
            if(contactForce[i].y < 0.05f * sprungMass) col = Color.white;

            int axle = (i<2) ? 0 : 1;
            
            for(int m=0; m<tireRayCount.y; m++)
            {
                float origin_offset = (1 - (2*m / (tireRayCount.y-1))) * tireWidthFrac * tireDiam/2;
                Vector3 rayLocalOrigin = new Vector3(localOrigin.x + origin_offset, localOrigin.y, localOrigin.z);
                Vector3 rayOrigin = transform.TransformPoint(rayLocalOrigin);

                RaycastHit hit;
                if (Physics.Raycast(rayOrigin, direction, out hit, tireDiam/2) && hit.transform != this.transform && hit.transform.gameObject.layer != 6)
                {   
                    Debug.DrawRay(rayOrigin, direction * tireDiam/2, Color.red);
                    Debug.DrawRay(rayOrigin, direction * hit.distance, col);

                    //Radial Force
                    float dx = tireDiam/2 - hit.distance;
                    float k = tire_k * tireRaySpread / (tireRayCount.y * tireRayCount.x * 20);
                    float damping = (!unsprungFrame) ? tire_damp : 0.5f * 2 * Mathf.Sqrt(tire_k * weightDis[axle] / 2);
                    float f_temp = Mathf.Max(0f, k * dx - tireVel[i] * damping);
                    Vector2 f = new Vector2(f_temp, f_temp); //x is longitudinal component and y is vertical component

                    float ang = 90 * Mathf.Deg2Rad - angle; //angle between ray and vertical; positive if in front of vertical ray, negative if behind
                
                    f = new Vector2(f.x * Mathf.Sin(Mathf.Abs(ang)), f.y * Mathf.Cos(Mathf.Abs(ang)));
                    if(ang > 0) f = new Vector2(-f.x, f.y);

                    force += new Vector3(0f, f.y, 0f);
                }
                else
                {
                    Debug.DrawRay(rayOrigin, direction * tireDiam/2, col);
                }
            }
        }

        //Grip Force
        Surface sf = InterpolateSurface(surfaceInterp, base_tire_groove + extra_tire_groove, true);

        float B = sf.B * (1 + 0.4375f * track_tire);
        float C = sf.C * (1 - 0.125f * track_tire);
        float D = sf.D * (1 + track_tire);
        float E = sf.E * (1 - 0.1625f * track_tire);

        float f_lat = Mathf.Abs(force.y) * D * Mathf.Sin(C * Mathf.Atan(B * slipAngle[i] - E * (B * slipAngle[i] - Mathf.Atan(B * slipAngle[i])))); //in X direction
        float f_long = Mathf.Abs(force.y) * D * Mathf.Sin(C * Mathf.Atan(B * slipRatio[i] - E * (B * slipRatio[i] - Mathf.Atan(B * slipRatio[i])))); //in Z direction
        
        float f_max = Mathf.Abs(force.y) * D;
        float f_combined = Mathf.Sqrt(Mathf.Pow(f_lat, 2) + Mathf.Pow(f_long, 2));
        float factor = 1;
        if(float.IsNormal(f_max / f_combined)) factor = f_max / f_combined;
        if(factor < 1)
        {
            f_lat = f_lat * factor;
            f_long = f_long * factor;
        }
        if(float.IsNormal(f_combined / f_max)) gripScaling[i] = f_combined / f_max;

        if(ctrVel[i].magnitude > 0.5f || Mathf.Abs(wheelTorque[i]) > 1f || (!is_EV && gear != 0))
        {
            force += new Vector3(f_lat, 0f, f_long);
            not_stat += 1;
        }
        else
        {
            wheelSpeed[i] = 0;
        }

        //Add tire lateral and longitudinal forces to vehicle
        Vector3 tireRight = -Vector3.Cross(tireFwd[i], transform.up);
        if(physicsUpdate) rb.AddForceAtPosition(NormalV3(force.x * tireRight + force.z * tireFwd[i]), origin - transform.up * tireDiam * 0.5f);
        
        return NormalV3(force);
    }

    Vector3 SteerSolver(int i)
    {
        Vector3 fwd = Vector3.zero;

        //Apply ackermann
        float ackermann = (trackwidth / wheelbase) * ackermann_percent;
        float steerCot = Mathf.Cos(Mathf.Abs(steerAngle) * Mathf.Deg2Rad) / Mathf.Sin(Mathf.Abs(steerAngle) * Mathf.Deg2Rad);
        int sign = ((steerAngle < 0 && i == 0) || (steerAngle >= 0 && i == 1)) ? -1 : 1;
        float newCot = steerCot + 0.5f * ackermann * sign;
        float steerAng = Mathf.Atan(1 / newCot) * Mathf.Rad2Deg * Mathf.Sign(steerAngle);
        splitSteerAngle[i] = steerAng;

        float angle = 90 - steerAng; //convert to trigo circle
        angle = angle * Mathf.Deg2Rad;
        fwd = transform.forward * Mathf.Sin(angle) + transform.right * Mathf.Cos(angle);

        return fwd.normalized;
    }

    float EngineSpeed(float wheelSpd)
    {
        float eng_spd = 0;
        float shaft_spd = 0; //driveshaft angular velocity, for ICE
        
        if (is_EV)
        {
            eng_spd = wheelSpd * finalDrive;
            if(gear == -1) eng_spd *= reverseRatio;
        }
        else
        {
            shaft_spd = wheelSpd * finalDrive;

            if(gear == -1)
            {
                eng_spd = shaft_spd * reverseRatio;
            }
            else if(gear != 0 && gear < gearRatio.Length)
            {
                eng_spd = shaft_spd * gearRatio[gear];
            }

            if(eng_spd < idle_rpm / ToRpm) eng_spd = idle_rpm / ToRpm;
        }

        return eng_spd;
    }

    float WheelTorque(int i) //the driving/braking torque at the wheel hub, in Nm, positive so that the force at the contact point is acting back (to z-)
    {
        float dr_tor = 0;
        float br_tor = 0;

        //DRIVING TORQUE
        float spd = 0;
        float factor = 0;
        int other = 0;
        if(drive == driveType.FWD && i < 2)
        {
            spd = engineSpeed[i];
            factor = 0.5f;
            if(gear!=0 || is_EV) engineSpeed[4] = (engineSpeed[0] + engineSpeed[1]) / 2;

            other = 0;
            if(i == 0)
            {
                other = 1;
            }
        }
        else if(drive == driveType.RWD && i > 1)
        {
            spd = engineSpeed[i];
            factor = 0.5f;
            if(gear!=0 || is_EV) engineSpeed[4] = (engineSpeed[2] + engineSpeed[3]) / 2;

            other = 2;
            if(i == 2)
            {
                other = 3;
            }
        }
        else if(drive == driveType.EWD)
        {
            spd = engineSpeed[i];
            factor = 0.25f;
            if(gear!=0 || is_EV) engineSpeed[4] = (engineSpeed[0] + engineSpeed[1] + engineSpeed[2] + engineSpeed[3]) / 4;

            lockDifferential = false;
        }
        else if(drive == driveType.AWD)
        {
            spd = engineSpeed[i];

            float forceSum = 0;
            float spdSum = 0;
            for (int j=0; j<4; j++)
            {
                forceSum += contactForce[j].y;
                spdSum += engineSpeed[j] * contactForce[j].y;
            }
            factor = contactForce[i].y / forceSum;
            if(gear!=0 || is_EV) engineSpeed[4] = spdSum / forceSum;

            lockDifferential = false;
        }

        //Lock Differential
        if (lockDifferential)
        {
            if(contactForce[other].y > contactForce[i].y)
            {
                spd = engineSpeed[other];
                engineSpeed[i] = engineSpeed[other];
                engineSpeed[4] = engineSpeed[other];
            }
        }

        //Apply power
        if (is_EV && engineOn)
        {
            float rated_spd = rated_rpm / ToRpm;
            dr_tor = (shaftpower * 1000 / rated_spd) * factor;
                
            //Cap angular speed
            if(Mathf.Abs(spd) > 0.9f * rated_spd)
            {
                dr_tor = dr_tor * (Mathf.Abs(spd) - rated_spd) / (0.1f * rated_spd);
            }

            dr_tor = throttle * dr_tor;
        }
        else if(!is_EV)
        {
            float redline_spd = redline_rpm / ToRpm;
            float eval = spd / redline_spd;
            float power_tor = (spd==0) ? 0 : shaftpower * 2500 * PowerCurve.Evaluate(eval) * factor / spd;
            power_tor *= (gear == -1) ? Mathf.Abs(reverseRatio) : gearRatio[gear];

            if (engineOn)
            {
                //Cap angular speed
                if(spd > redline_spd || gear == 0)
                {
                    power_tor = 0;
                }

                //Drop clutch when entering into gear
                if(spd > 1.01f * idle_rpm / ToRpm || throttle > 0.1f)
                {
                    power_tor = throttle * power_tor;
                }
                else if(gear != 0)
                {
                    float des_wheel_spd = (gear == -1) ? spd / (finalDrive * reverseRatio) : spd / (finalDrive * gearRatio[gear]);
                    float t = wheelSpeed[i] / des_wheel_spd;
                    power_tor = Mathf.Lerp(1, power_tor, t);
                    power_tor *= 1 - brake;
                }

                dr_tor += power_tor;
            }

            //Engine Braking
            float tor_red = shaftpower * PowerCurve.Evaluate(1) * 1000 / redline_spd;
            float eng_br = engine_friction * tor_red * eval * Mathf.Sign(wheelSpeed[i]);
            if(factor != 0 && gear != 0 && localVel.magnitude > 5) dr_tor -= eng_br;
        }
        if(gear == -1) dr_tor = -dr_tor;

        //BRAKING TORQUE
        float maxBrakeForce = sprungMass * brakeTarget_g * g;
        float maxBrakeTorque = maxBrakeForce * tireDiam * 0.5f;
        br_tor = brake * maxBrakeTorque;
        if(i < 2)
        {
            br_tor = br_tor * brakeBias_f;
        }
        else
        {
            br_tor = br_tor * brakeBias_r;
        }
        br_tor = br_tor * Mathf.Sign(wheelSpeed[i]);
        if(localVel.magnitude < 4) br_tor /= 15;

        return dr_tor - br_tor;
    }

    float WheelSpeed(int i)
    {
        float vel_ang = 0;
        float accel_ang = 0;

        //Rolling Resistance
        float resistance = rolling_resistance * contactForce[i].y * Mathf.Sign(wheelSpeed[i]);
        if (ctrVel[i].magnitude < 1) resistance = resistance * ctrVel[i].magnitude;
        
        //Find torque
        wheelTorque[i] = WheelTorque(i);
        float contactTorque = contactForce[i].z * tireDiam * 0.5f;
        float torque = wheelTorque[i] - contactTorque - (resistance * tireDiam * 0.5f); //positive so that the force at the contact point is acting back (to z-)
        float inertia = 0.5f * wheelMass * Mathf.Pow(tireDiam/2, 2);
        if(float.IsNaN(torque)) torque = 0;

        //Find inertia
        float inert = inertia;
        if(drive == driveType.FWD && i < 2) inert += engine_inertia/2;
        if(drive == driveType.RWD && i > 1) inert += engine_inertia/2;
        if(drive == driveType.AWD || drive == driveType.EWD) inert += engine_inertia/4;

        //Integrate
        accel_ang = torque / inert;
        vel_ang = prev_vel_ang[i] + accel_ang * Time.fixedDeltaTime;

        //Limit speed to rated rpm / redline
        float spin_limit = (is_EV) ? rated_rpm / finalDrive : redline_rpm / (finalDrive * gearRatio[gearRatio.Length-1]);
        spin_limit *= 1.02f / ToRpm;
        vel_ang = Mathf.Clamp(vel_ang, -spin_limit, spin_limit);

        prev_vel_ang[i] = vel_ang;

        if(ctrVel[i].magnitude < 0.1f) vel_ang = vel_ang * ctrVel[i].magnitude;

        if(handbrake && i > 1) return 0;

        return vel_ang;
    }

    float SlipAngle(int i, Vector3 tireCtr, Vector3 fwd)
    {
        float angle = 0;

        ctrVel[i] = (tireCtr - prevCtrPos[i]) / Time.fixedDeltaTime;
        angle = Vector3.SignedAngle(fwd, ctrVel[i], -transform.up);

        if(Mathf.Abs(angle) > 90) angle = -Vector3.SignedAngle(-fwd, ctrVel[i], -transform.up);

        prevCtrPos[i] = tireCtr;

        if (ctrVel[i].magnitude < 1 && wheelTorque[i] < 1)
        {
            angle = angle * ctrVel[i].magnitude;
        }
        //if(i==0) Debug.Log(slipAngle[i]);

        if(float.IsNaN(angle)) return 0;

        return angle * Mathf.Deg2Rad;
    }

    float SlipRatio(int i)
    {
        float ratio = 0;

        wheelSpeed[i] = WheelSpeed(i);
    
        if(Vector3.Angle(tireFwd[i], ctrVel[i]) > 90){
            ctrVel_sign[i] = -1;
        }
        else
        {
            ctrVel_sign[i] = 1;
        }

        float contactVel = wheelSpeed[i] * tireDiam * 0.5f;
        ratio = (contactVel - ctrVel[i].magnitude * ctrVel_sign[i]) / Mathf.Max(Mathf.Abs(contactVel), ctrVel[i].magnitude);

        if (ctrVel[i].magnitude < 1 && wheelTorque[i] < 1)
        {
            ratio = ratio * ctrVel[i].magnitude;
        }

        if(float.IsNaN(ratio)) return 0;

        return ratio;
    }

    void DrawWheels(int i, Vector3 origin)
    {
        wheelAng[i] = wheelAng[i] + wheelSpeed[i] * Time.fixedDeltaTime;
        
        for(int j=0; j<=5; j++)
        {
            float angle = wheelAng[i] + 2 * Mathf.PI * j / 5; //in rad
            Vector3 direction = -transform.up * Mathf.Sin(angle) + tireFwd[i] * Mathf.Cos(angle);

            Debug.DrawRay(origin, direction * tireDiam/2, Color.white);
        }

        //Spin and move shell wheels
        if (currentShell == null)
        {
            base_wheels[i].gameObject.SetActive(true);
            Vector3 tempPos = base_wheels[i].localPosition;
            float posZ = (i<2) ? wheelbase/2 : -wheelbase/2;
            float posX = (i%2==0) ? -trackwidth/2 - 0.08f : trackwidth/2 + 0.08f;
            Vector3 newPos = new Vector3(posX, (tirePos[i] - tireDiam/2 - base_wheel_offset) / transform.localScale.y, posZ);
            base_wheels[i].localPosition = NormalV3(newPos);
        }
        else
        {
            currentShell.GetComponent<ShellHandler>().MoveWheels(i, wheelAng[i], tirePos[i] - tireDiam/2, clearance, (shells[shellNr].localPos.y + shells[shellNr].tireVertOffset) * shells[shellNr].cubeScale.y * (height - clearance));
            base_wheels[i].gameObject.SetActive(false);
        }
    }

    void InputControls()
    {
        keyboardInput = !(Gamepad.all.Count > 0);
        
        //Rumble gamepad
        if(!keyboardInput) RumbleGamepad();
        
        //AXIS INPUTS
        float maxAng = maxSteerAngle - steerMaxNerf * Mathf.Pow(localVel.magnitude, 0.55f);
        maxAng = Mathf.Clamp(maxAng, OptimalSlip(InterpolateSurface(surfaceInterp, base_tire_groove + extra_tire_groove, false), track_tire).x, maxSteerAngle);
        if (keyboardInput)
        {
            if (W.ReadValue<float>() != 0)
            {
                throttle += 2.5f * Time.deltaTime;
            }
            else
            {
                throttle -= 2.5f * Time.deltaTime;
            }
            throttle = Mathf.Clamp(throttle, 0f, 1f);

            if (S.ReadValue<float>() != 0)
            {
                brake += 2.5f * Time.deltaTime;
            }
            else
            {
                brake -= 2.5f * Time.deltaTime;
            }
            brake = Mathf.Clamp(brake, 0f, 1f);

            float strspd = Mathf.Clamp(steerSpeed - 0.35f * steerSpeedNerf * localVel.magnitude, 0.1f * steerSpeed, steerSpeed);
            if (D.ReadValue<float>() != 0)
            {
                steerAngle += strspd * Time.deltaTime;
            }
            else if (A.ReadValue<float>() != 0)
            {
                steerAngle -= strspd * Time.deltaTime;
            }
            else
            {
                steerAngle -= strspd * Time.deltaTime * Mathf.Sign(steerAngle);
            }
            steerAngle = Mathf.Clamp(steerAngle, -maxAng, maxAng);
        }
        else
        {
            float steer_raw = Steer.ReadValue<float>();
            steerAngle = sensitivity.Evaluate(Mathf.Abs(steer_raw)) * Mathf.Sign(steer_raw) * maxAng;
            throttle = sensitivity_trigger.Evaluate(Accel.ReadValue<float>());
            brake = sensitivity_trigger.Evaluate(Brake.ReadValue<float>());
        }

        //Debug.Log("S: " + steerAngle + "   " + localVel.magnitude * 3.6f + " km/h   " + localAccel.magnitude / g + " g");
        //Debug.Log(wheelSpeed[0] + "   " + wheelAng[0]);

        //REGULAR INPUTS, new input system
        //Upshift & Downshift
        shift_t += Time.deltaTime;
        if (Upshift.WasPressedThisFrame() && ((gear == -1 && is_EV) || (!is_EV && gear < gearRatio.Length-1)) && !handbrake && shift_t > shift_speed)
        {
            gear++;
            shift_t = 0;
        }
        float eng_spd_post_dsfht = (gear < 2) ? 0 : engineSpeed[5] * gearRatio[gear-1] / gearRatio[gear];
        if (Downshift.WasPressedThisFrame() && ((gear == 0 && is_EV) || (!is_EV && gear > -1 && eng_spd_post_dsfht < 1.1f * redline_rpm / ToRpm)) && !handbrake && shift_t > shift_speed)
        {
            gear--;
            shift_t = 0;
        }

        //Handbrake
        if (Handbrake.WasPressedThisFrame())
        {
            handbrake = true;
            saveGear = gear;
            gear = 0;
        }
        if (Handbrake.WasReleasedThisFrame())
        {
            handbrake = false;
            gear = saveGear;
        }

        //Ignition
        if (Ignition.WasPressedThisFrame() && infoIndex.z == 0)
        {
            engineOn = !engineOn;
        }

        //Info Panel Navigation
        if (OpenPanel.WasPressedThisFrame())
        {
            if(infoIndex.z == 0)
            {
                infoIndex.z = 1;
            }
            else
            {
                infoIndex.z = 0;
                infoIndex.y = 0;
                track_license.SetActive(false);
            }
        }
        if (PanelUp.WasPressedThisFrame() && infoIndex.z == 1)
        {
            if(infoIndex.y > 0)
            {
                infoIndex.y--;
            }
            else
            {
                infoIndex.y = infoMax.y - 1;
            }
        }
        if (Ignition.WasPressedThisFrame() && infoIndex.z == 1)
        {
            if(infoIndex.y < infoMax.y - 1)
            {
                infoIndex.y++;
            }
            else
            {
                infoIndex.y = 0;
            }
        }

        //Camera Change and Info Panel Switching
        infoMax.x = 2;
        if (NextCam.WasPressedThisFrame())
        {
            if(infoIndex.z == 0)
            {
                if(camIndex < camPos.Length - 1)
                {
                    camIndex++;
                }
                else
                {
                    camIndex = 0;
                }
            }
            else
            {
                //Tab
                if(infoIndex.y == 0)
                {
                    infoIndex.x++;
                    if(infoIndex.x >= infoMax.x) infoIndex.x = 0;
                }
                
                if(infoIndex.x == 0) //Setup
                {
                    if(infoIndex.y == 1)
                    {
                        CarChange(1);
                    }
                    if(infoIndex.y == 2)
                    {
                        if(extra_ARB[0] < 0.98f) extra_ARB[0] += 0.05f;
                    }
                    if(infoIndex.y == 3)
                    {
                        if(extra_ARB[1] < 0.98f) extra_ARB[1] += 0.05f;
                    }
                    if(infoIndex.y == 4)
                    {
                        if(brakeBias_f < 0.98f) brakeBias_f += 0.05f;
                        brakeBias_r = 1 - brakeBias_f;
                    }
                    if(infoIndex.y == 5)
                    {
                        if(aeroBalance_f < 0.98f) aeroBalance_f += 0.05f;
                        aeroBalance_r = 1 - aeroBalance_f;
                    }
                    if(infoIndex.y == 6)
                    {
                        lockDifferential = !lockDifferential;
                    }
                    if(infoIndex.y == 7)
                    {
                        autoshift = !autoshift;
                    }
                }
                else if(infoIndex.x == 1) //Circuit
                {
                    if(infoIndex.y == 1)
                    {
                        circuit_change = 1;
                    }
                    if(infoIndex.y == 2)
                    {
                        surfaceInterp.x += 1;
                        if(surfaceInterp.x >= surfaces.Length) surfaceInterp.x = 0;
                    }
                    if(infoIndex.y == 3)
                    {
                        surfaceInterp.y += 1;
                        if(surfaceInterp.y >= surfaces.Length) surfaceInterp.y = 0;
                    }
                    if(infoIndex.y == 4)
                    {
                        surfaceInterp.z += 0.1f;
                        surfaceInterp.z = Mathf.Clamp01(surfaceInterp.z);
                    }
                    if(infoIndex.y == 5)
                    {
                        if(base_tire_groove + extra_tire_groove < 0.95f) extra_tire_groove += 0.1f;
                    }
                }
            }
        }
        if (PrevCam.WasPressedThisFrame())
        {
            if(infoIndex.z == 0)
            {
                if(camIndex > 0)
                {
                    camIndex--;
                }
                else
                {
                    camIndex = camPos.Length-1;
                }
            }
            else
            {
                //Tab
                if(infoIndex.y == 0)
                {
                    infoIndex.x--;
                    if(infoIndex.x < 0) infoIndex.x = infoMax.x - 1;
                }
                
                if(infoIndex.x == 0) //Setup
                {
                    if(infoIndex.y == 1)
                    {
                        CarChange(-1);
                    }
                    if(infoIndex.y == 2)
                    {
                        if(extra_ARB[0] > -0.98f) extra_ARB[0] -= 0.05f;
                    }
                    if(infoIndex.y == 3)
                    {
                        if(extra_ARB[1] > -0.98f) extra_ARB[1] -= 0.05f;
                    }
                    if(infoIndex.y == 4)
                    {
                        if(brakeBias_f > 0.02f) brakeBias_f -= 0.05f;
                        brakeBias_r = 1 - brakeBias_f;
                    }
                    if(infoIndex.y == 5)
                    {
                        if(aeroBalance_f > 0.02f) aeroBalance_f -= 0.05f;
                        aeroBalance_r = 1 - aeroBalance_f;
                    }
                    if(infoIndex.y == 6)
                    {
                        lockDifferential = !lockDifferential;
                    }
                    if(infoIndex.y == 7)
                    {
                        autoshift = !autoshift;
                    }
                }
                else if(infoIndex.x == 1) //Circuit
                {
                    if(infoIndex.y == 1)
                    {
                        circuit_change = -1;
                    }
                    if(infoIndex.y == 2)
                    {
                        surfaceInterp.x -= 1;
                        if(surfaceInterp.x < 0) surfaceInterp.x = surfaces.Length - 1;
                    }
                    if(infoIndex.y == 3)
                    {
                        surfaceInterp.y -= 1;
                        if(surfaceInterp.y < 0) surfaceInterp.y = surfaces.Length - 1;
                    }
                    if(infoIndex.y == 4)
                    {
                        surfaceInterp.z -= 0.1f;
                        surfaceInterp.z = Mathf.Clamp01(surfaceInterp.z);
                    }
                    if(infoIndex.y == 5)
                    {
                        if(base_tire_groove + extra_tire_groove > 0.05f) extra_tire_groove -= 0.1f;
                    }
                }
            }
        }

        //Back to editor
        if (Back.WasPressedThisFrame() && SceneManager.GetActiveScene().name != "Editor")
        {
            PauseGame();
        }
    }

    void RumbleGamepad()
    {
        float rumble = 0;
        for(int i=0; i<4; i++)
        {
            if(gripScaling[i] > 1) rumble += Mathf.Log(gripScaling[i], 15);
        }

        float s_low = rumble / 10;
        float s_high = rumble / 5;
        float factor = (wheelbase < 2) ? 0.4f : 1;

        if(localVel.magnitude < 10) factor = 0;
        Gamepad.current.SetMotorSpeeds(s_low * factor, s_high * factor);
    }

    void CarChange(int direction)
    {
        //Find current car
        List<CarData> cars = FileHandler.LoadAllCars();
        int index = 0;
        int ignoredIndex = -1;
        for(int i=0; i<cars.Count; i++)
        {
            if(cars[i].carName == carName && !cars[i].loaderIgnore)
            {
                index = i;
            }
            if(cars[i].loaderIgnore) ignoredIndex = i;
        }
        if(savedData.loaderIgnore == true) index = ignoredIndex;
        index = index + direction;
        index = (index < cars.Count) ? index : 0;
        index = (index >= 0) ? index : cars.Count - 1;
            
        //Load next car
        string name = (!cars[index].loaderIgnore) ? cars[index].carName : "temp_car";
        FromCarData(name);

        if(gear!=0) gear = gearRatio.Length - 1;
        prevLap[1] = 0;
        prevLap[0] = 0;
        thisLap = -1;
    }

    //Find optimal slip angle and ratio
    Vector2 OptimalSlip(Surface sf, float tire)
    {
        Vector2 best_a = Vector2.zero; //first the angle, then the max value
        Vector2 best_r = Vector2.zero;
        for(int i=0; i<400; i++)
        {
            float ang = (i/10f) * Mathf.Deg2Rad;
            float rat = i/100f;

            float B = sf.B * (1 + 0.4375f * tire);
            float C = sf.C * (1 - 0.125f * tire);
            float D = sf.D * (1 + tire);
            float E = sf.E * (1 - 0.1625f * tire);
            
            float f_ang = D * Mathf.Sin(C * Mathf.Atan(B * ang - E * (B * ang - Mathf.Atan(B * ang)))); //in X direction
            float f_rat = D * Mathf.Sin(C * Mathf.Atan(B * rat - E * (B * rat - Mathf.Atan(B * rat)))); //in Z direction
        
            if(f_ang > best_a.y)
            {
                best_a.x = ang;
                best_a.y = f_ang;
            }
            if(f_rat > best_r.y)
            {
                best_r.x = rat;
                best_r.y = f_rat;
            }
        }

        return new Vector2(best_a.x * Mathf.Rad2Deg, best_r.x);
    }

    Vector3 PID_Force(Vector3 targetVel)
    {
        float dt = Time.fixedDeltaTime;

        if(dt == 0) return Vector3.zero;

        Vector3 error = targetVel - rb.linearVelocity;

        integral[0] += error * dt;
        //integral = Vector3.ClampMagnitude(integral, 10f);

        Vector3 derivative = (error - prevError[0]) / dt;
        //derivative = Vector3.ClampMagnitude(derivative, 100f);
        prevError[0] = error;
        
        Vector3 accel_required = kp[0] * error + ki[0] * integral[0] + kd[0] * derivative;

        return Vector3.ClampMagnitude(accel_required * sprungMass, sprungMass * g);
    }

    Vector3 PID_Torque(Vector3 targetVel)
    {
        float dt = Time.fixedDeltaTime;

        if(dt == 0) return Vector3.zero;

        Vector3 error = targetVel - rb.angularVelocity;

        integral[1] += error * dt;
        //integral = Vector3.ClampMagnitude(integral, 10f);

        Vector3 derivative = (error - prevError[1]) / dt;
        //derivative = Vector3.ClampMagnitude(derivative, 100f);
        prevError[1] = error;
        
        Vector3 accel_required = kp[1] * error + ki[1] * integral[1] + kd[1] * derivative;

        return Vector3.ClampMagnitude(accel_required, sprungMass * g);
    }

    Vector3 AeroLoads(float percent, float rideHeight, int axle)
    {
        float frontalArea = (frontalAreaOverride > 0) ? frontalAreaOverride : height * trackwidth;
        frontalArea *= 0.5f;
        float opt_pos = tireDiam / 2;

        float cd_axle = percent * cd;
        float cl_axle = percent * (ratio_LD * cd) * (1 - aero_sensitivity[axle] * Mathf.Pow(rideHeight - opt_pos, 2));

        //Airflow angle
        float trig = Mathf.Cos(Vector3.Angle(transform.forward, transform.TransformDirection(localVel)) * Mathf.Deg2Rad);
        if(trig < 0) trig = 0;
        
        Vector3 drag = 0.5f * airDensity * frontalArea * Mathf.Pow(localVel.magnitude, 2) * cd_axle * -transform.forward;
        Vector3 lift = 0.5f * airDensity * frontalArea * Mathf.Pow(localVel.magnitude, 2) * cl_axle * trig * transform.up;

        //Debug.Log(frontalArea);
        //Debug.Log((localVel.magnitude * ToKph).ToString("F1") + " km/h   " + (trueAccel.magnitude / g).ToString("F2") + " g   " + drag.magnitude.ToString("F1") + " N   " + lift.magnitude.ToString("F1") + " N");
        
        return drag + lift;
    }

    //Saving car
    public void ToCarData(bool loaderIgnore = false, string file_name = null)
    {   
        CarData data = new CarData();
        data.carName = carName;
        data.loaderIgnore = loaderIgnore;
        int dig = 2;

        //Chassis & Mass
        data.wheelbase = wheelbase.ToString("F" + dig.ToString());
        data.trackwidth = trackwidth.ToString("F" + dig.ToString());
        data.height = height.ToString("F" + dig.ToString());
        data.sprungMass = sprungMass.ToString("F" + dig.ToString());
        data.COG = new string[3];
        for (int i=0; i<3; i++)
        {
            data.COG[i] = COG[i].ToString("F" + dig.ToString());
        }
        data.maxSteerAngle = maxSteerAngle.ToString("F" + dig.ToString());
        data.steerSpeed = steerSpeed.ToString("F" + dig.ToString());
        data.steerSpeedNerf = steerSpeedNerf.ToString("F" + dig.ToString());
        data.steerMaxNerf = steerMaxNerf.ToString("F" + dig.ToString());
        data.shellName = shellName;

        //Tire
        data.tireDiam = tireDiam.ToString("F" + dig.ToString());
        data.tire_k = tire_k.ToString("F" + dig.ToString());
        data.tire_damp = tire_damp.ToString("F" + dig.ToString());
        data.rolling_resistance = rolling_resistance.ToString("F" + dig.ToString());
        data.track_tire = track_tire.ToString("F" + dig.ToString());
        data.base_tire_groove = base_tire_groove.ToString("F" + dig.ToString());

        //Suspension
        data.clearance = clearance.ToString("F" + dig.ToString());
        data.ackermann_percent = ackermann_percent.ToString("F" + dig.ToString());
        data.unsprungFrame = unsprungFrame;
        data.wheelMass = wheelMass.ToString("F" + dig.ToString());
        data.fq = new string[fq.Length];
        for (int i=0; i<fq.Length; i++)
        {
            data.fq[i] = fq[i].ToString("F" + dig.ToString());
        }
        data.rollGradient = rollGradient.ToString("F" + dig.ToString());
        data.extra_ARB = new string[extra_ARB.Length];
        for (int i=0; i<extra_ARB.Length; i++)
        {
            data.extra_ARB[i] = extra_ARB[i].ToString("F" + dig.ToString());
        }
        data.antiDive = antiDive.ToString("F" + dig.ToString());
        data.antiLift = antiLift.ToString("F" + dig.ToString());
        data.ratioDamp_c = ratioDamp_c.ToString("F" + dig.ToString());
        data.ratioDamp_r = ratioDamp_r.ToString("F" + dig.ToString());

        //Engine & Braking
        data.is_EV = is_EV;
        data.kw_power = (is_EV) ? shaftpower.ToString("F" + dig.ToString()) : "0";
        data.rated_rpm = (is_EV) ? rated_rpm.ToString("F" + dig.ToString()) : "0";
        data.horsepower = (is_EV) ? "0" : (shaftpower / ToKw).ToString("F" + dig.ToString());
        data.redline_rpm = (is_EV) ? "0" : redline_rpm.ToString("F" + dig.ToString());
        data.idle_rpm = (is_EV) ? "0" : idle_rpm.ToString("F" + dig.ToString());
        data.engine_inertia = engine_inertia.ToString("F" + dig.ToString());
        data.engine_friction = (is_EV) ? "0" : engine_friction.ToString("F" + dig.ToString());
        data.finalDrive = finalDrive.ToString("F" + dig.ToString());
        data.reverseRatio = reverseRatio.ToString("F" + dig.ToString());
        if (!is_EV)
        {
            data.gearRatio = new string[gearRatio.Length];
            for (int i=0; i<gearRatio.Length; i++)
            {
                data.gearRatio[i] = gearRatio[i].ToString("F" + dig.ToString());
            }
        }
        data.drive = drive;
        data.lockDifferential = lockDifferential;
        data.brakeTarget_g = brakeTarget_g.ToString("F" + dig.ToString());
        data.brakeBias_f = brakeBias_f.ToString("F" + dig.ToString());

        //Aerodynamics
        data.cd = cd.ToString("F" + dig.ToString());
        data.ratio_LD = ratio_LD.ToString("F" + dig.ToString());
        data.frontalAreaOverride = frontalAreaOverride.ToString("F" + dig.ToString());
        data.aeroBalance_f = aeroBalance_f.ToString("F" + dig.ToString());
        data.aero_sensitivity = new string[aero_sensitivity.Length];
        for (int i=0; i<aero_sensitivity.Length; i++)
        {
            data.aero_sensitivity[i] = aero_sensitivity[i].ToString("F" + dig.ToString());
        }

        //Effects
        data.engineGain = new Vector4[engineGain.Length];
        for(int i=0; i<engineGain.Length; i++)
        {
            data.engineGain[i] = engineGain[i];
        }
        data.gearGain = gearGain;

        FileHandler.SaveCar(data, file_name);
    }

    //Loading car
    public void FromCarData(string load_car, CarData loadData = null)
    {
        if((load_car == null || load_car == "") && loadData == null) return;

        if(localVel.magnitude < 10) physicsUpdate = false;

        CarData data = (loadData==null) ? FileHandler.LoadCar(load_car) : loadData;
        savedData = data;
        carName = data.carName;

        //Chassis & Mass
        wheelbase = float.Parse(data.wheelbase);
        trackwidth = float.Parse(data.trackwidth);
        height = float.Parse(data.height);
        sprungMass = float.Parse(data.sprungMass);
        for (int i=0; i<3; i++)
        {
            COG[i] = float.Parse(data.COG[i]);
        }
        maxSteerAngle = float.Parse(data.maxSteerAngle);
        steerSpeed = float.Parse(data.steerSpeed);
        steerSpeedNerf = float.Parse(data.steerSpeedNerf);
        steerMaxNerf = float.Parse(data.steerMaxNerf);
        shellName = data.shellName;

        //Tire
        tireDiam = float.Parse(data.tireDiam);
        tire_k = float.Parse(data.tire_k);
        tire_damp = float.Parse(data.tire_damp);
        rolling_resistance = float.Parse(data.rolling_resistance);
        track_tire = float.Parse(data.track_tire);
        base_tire_groove = float.Parse(data.base_tire_groove);

        //Suspension
        clearance = float.Parse(data.clearance);
        ackermann_percent = float.Parse(data.ackermann_percent);
        unsprungFrame = data.unsprungFrame;
        wheelMass = float.Parse(data.wheelMass);
        fq = new float[data.fq.Length];
        for (int i=0; i<fq.Length; i++)
        {
            fq[i] = float.Parse(data.fq[i]);
        }
        rollGradient = float.Parse(data.rollGradient);
        extra_ARB = new float[data.extra_ARB.Length];
        for (int i=0; i<extra_ARB.Length; i++)
        {
            extra_ARB[i] = float.Parse(data.extra_ARB[i]);
        }
        antiDive = float.Parse(data.antiDive);
        antiLift = float.Parse(data.antiLift);
        ratioDamp_c = float.Parse(data.ratioDamp_c);
        ratioDamp_r = float.Parse(data.ratioDamp_r);

        //Engine & Braking
        is_EV = data.is_EV;
        shaftpower = (is_EV) ? float.Parse(data.kw_power) : float.Parse(data.horsepower) * ToKw;
        rated_rpm = float.Parse(data.rated_rpm);
        redline_rpm = float.Parse(data.redline_rpm);
        idle_rpm = float.Parse(data.idle_rpm);
        engine_inertia = float.Parse(data.engine_inertia);
        engine_friction = float.Parse(data.engine_friction);
        finalDrive = float.Parse(data.finalDrive);
        reverseRatio = float.Parse(data.reverseRatio);
        if (!data.is_EV)
        {
            gearRatio = new float[data.gearRatio.Length];
            for (int i=0; i<gearRatio.Length; i++)
            {
                gearRatio[i] = (data.gearRatio[i] != null && i < data.gearRatio.Length) ? float.Parse(data.gearRatio[i]) : 0;
            }
        }
        else
        {
            gearRatio = new float[0];
        }
        drive = data.drive;
        lockDifferential = data.lockDifferential;
        brakeTarget_g = float.Parse(data.brakeTarget_g);
        brakeBias_f = float.Parse(data.brakeBias_f);

        //Aerodynamics
        cd = float.Parse(data.cd);
        ratio_LD = float.Parse(data.ratio_LD);
        frontalAreaOverride = float.Parse(data.frontalAreaOverride);
        aeroBalance_f = float.Parse(data.aeroBalance_f);
        aero_sensitivity = new float[data.aero_sensitivity.Length];
        for (int i=0; i<aero_sensitivity.Length; i++)
        {
            aero_sensitivity[i] = float.Parse(data.aero_sensitivity[i]);
        }

        //Effects
        if (data.engineGain != null)
        {
            engineGain = new Vector4[data.engineGain.Length];
            for (int i=0; i<engineGain.Length; i++)
            {
                engineGain[i] = data.engineGain[i];
            }
        }
        else
        {
            engineGain = new Vector4[1];
        }
        gearGain = (data.gearGain!=null) ? data.gearGain : new Vector4(0.69f, 0.67f, 0.69f, 0.67f);

        VehicleSetUp();
    }

    float RoundSig(float value, int digits)
    {
        if(digits < 0) return 0;
        
        return float.Parse(value.ToString("F" + digits.ToString()));
    }

    void SoundEffects()
    {
        //Tire Noise
        tireSound[0].transform.localPosition = NormalV3(FA + new Vector3(-trackwidth/2, tirePos[0] - tireDiam/2, 0f));
        tireSound[1].transform.localPosition = NormalV3(FA + new Vector3(trackwidth/2, tirePos[1] - tireDiam/2, 0f));
        tireSound[2].transform.localPosition = NormalV3(RA + new Vector3(-trackwidth/2, tirePos[2] - tireDiam/2, 0f));
        tireSound[3].transform.localPosition = NormalV3(RA + new Vector3(trackwidth/2, tirePos[3] - tireDiam/2, 0f));
        Surface sf = InterpolateSurface(surfaceInterp, base_tire_groove + extra_tire_groove, false);
        for(int i=0; i<4; i++)
        {
            AudioSource audio = tireSound[i].GetComponent<AudioSource>();
            
            float factor = gripScaling[i];
            float vol_t = sf.baseVol_tire;
            float vol_for_pitch = 0;

            if(factor > tire_threshold && ctrVel[i].magnitude > 1 && contactForce[i].y > 0.05f * sprungMass)
            {
                if(factor < 1)
                {
                    float add = 0.65f * (tire_audio_sens.Evaluate(factor) - tire_threshold);
                    vol_t += add * sf.volMultiplier_tire;
                    vol_for_pitch += add;
                }
                else
                {
                    float add = 1 - tire_threshold;
                    vol_t += add * sf.volMultiplier_tire;
                    vol_for_pitch += add;
                }
            }
            if(Mathf.Abs(wheelTorque[i]) < 5) vol_t *= Mathf.Clamp01(ctrVel[i].magnitude / 15);

            float small_factor = (wheelbase < 2) ? 0.6f : 1f;
            audio.volume = Mathf.Lerp(audio.volume, vol_t * small_factor * sfx_volume / 5, 0.2f);
            audio.pitch = sf.basePitch_tire + vol_for_pitch * sf.pitchMultiplier_tire;
            audio.clip = sf.tire_noise;

            if(!audio.isPlaying && Time.timeScale != 0) audio.Play();
        }

        //Wind Noise
        windSound.volume = Mathf.Clamp01(Mathf.Pow(localVel.magnitude, 1.17f) * sfx_volume / 200);
        if(!windSound.isPlaying && Time.timeScale != 0) windSound.Play();

        //Engine Noise
        int bound = (engineGain.Length > engineSound.Length) ? engineSound.Length : engineGain.Length;
        if(is_EV) bound = 0;
        for(int i=0; i<bound; i++)
        {
            if(!engineSound[i].isPlaying && Time.timeScale != 0) engineSound[i].Play();
            
            float rpm_factor = Mathf.Clamp01(engineSpeed[5] * ToRpm / redline_rpm);
            float vol_e = (engineOn) ? engineGain[i].x + engineGain[i].y * rpm_factor * (0.2f + (throttle / 1.11f)) : 0;
            float pitch_e = (engineOn) ? engineGain[i].z + 1.1f*engineGain[i].w * rpm_factor : engineGain[i].z / 2;

            engineSound[i].volume = Mathf.Clamp01(Mathf.Lerp(engineSound[i].volume, vol_e, 1.1f) * sfx_volume / 10);
            engineSound[i].pitch = Mathf.Clamp(Mathf.Lerp(engineSound[i].pitch, pitch_e, 1.1f), -3f, 3f);
        }

        //Gear Noise
        float vol_g = 0;
        float pitch_g = 0;
        if (!is_EV)
        {
            //Transmission RPM
            float rpm_max_gear = redline_rpm / gearRatio[gearRatio.Length-1];
            float spd = (engineOn) ? engineSpeed[5] : engineSpeed[6];
            float ratio = (gear >= 0) ? gearRatio[gear] : Mathf.Abs(reverseRatio);
            float rpm_now_gear = (gear==0) ? 0 : spd * ToRpm / ratio;
            float gear_factor = Mathf.Clamp01(rpm_now_gear / rpm_max_gear);
            if(float.IsNaN(gear_factor)) gear_factor = 0;

            vol_g = (gear!=0 && localVel.magnitude > 2) ? gearGain.x + gearGain.y * gear_factor : 0;
            pitch_g = (gear!=0) ? gearGain.z + gearGain.w * gear_factor : gearGain.z / 2;
        }
        else
        {
            float spd = (engineOn) ? engineSpeed[5] : engineSpeed[6];
            float ev_factor = spd / (rated_rpm / ToRpm);

            vol_g = (localVel.magnitude > 2) ? gearGain.x + gearGain.y * throttle : 0;
            pitch_g = gearGain.z + gearGain.w * throttle;
        }
        gearSound.volume = Mathf.Lerp(gearSound.volume, vol_g, 1.1f) * sfx_volume / 10;
        gearSound.pitch = Mathf.Lerp(gearSound.pitch, pitch_g, 1.1f);
        if(!gearSound.isPlaying && Time.timeScale != 0) gearSound.Play();
    }

    void PauseSounds()
    {
        for(int i=0; i<4; i++) tireSound[i].GetComponent<AudioSource>().Pause();
        windSound.Pause();
        for(int i=0; i<engineSound.Length; i++) engineSound[i].Pause();
        gearSound.Pause();
    }

    void ShellScaler()
    {
        if(currentShell != null) Destroy(currentShell);
        if(shellName == "" || shellName == null)
        {
            currentShell = null;
            floor.SetActive(true);
            faShow.SetActive(true);
            raShow.SetActive(true);
            cogShow.SetActive(true);
            return;
        }

        //Find shell by name
        int nr = FindShellByName(shellName);
        if(nr>=0){
            shellNr = nr;
        }
        else
        {
            currentShell = null;
            return;
        }

        //Instantiate
        currentShell = UnityEngine.Object.Instantiate(shells[shellNr].shell, Vector3.zero, Quaternion.identity, this.transform);
        
        //Scale shell
        var sh = currentShell.GetComponent<ShellHandler>();
        Vector3 cubeScale = shells[shellNr].cubeScale;
        float x = (shells[shellNr].localRot.y == 180 || shells[shellNr].localRot.y == 0) ? trackwidth : wheelbase;
        float z = (shells[shellNr].localRot.y == 180 || shells[shellNr].localRot.y == 0) ? wheelbase : trackwidth;
        Vector3 scale = new Vector3(cubeScale.x * x, cubeScale.y * (height - clearance), cubeScale.z * z);

        //Position shell
        Vector3 pos = new Vector3(shells[shellNr].localPos.x * trackwidth, shells[shellNr].localPos.y * height + clearance, shells[shellNr].localPos.z * wheelbase);
        Vector3 rot = shells[shellNr].localRot;

        sh.ScaleShell(scale, pos, rot);

        //Hide floor and axles
        if (currentShell != null)
        {
            floor.SetActive(false);
            faShow.SetActive(false);
            raShow.SetActive(false);
            cogShow.SetActive(false);
        }
    }

    public int FindShellByName(string name)
    {
        int i = -1;
        int j = 0;
        while(j<shells.Length && i<0)
        {
            if (shells[j].shellName == name)
            {
                i = j;
            }
            j++;
        }

        return i;
    }

    void Autoshifter()
    {
        autoshift_t += Time.deltaTime;
        
        if(gear < 1 || is_EV) return;

        float engSpd = engineSpeed[5];
        float eng_spd_post_usfht = (gear >= gearRatio.Length-1) ? 0 : engSpd * gearRatio[gear+1] / gearRatio[gear];
        float eng_spd_post_dsfht = (gear < 2) ? 0 : engSpd * gearRatio[gear-1] / gearRatio[gear];

        if((Mathf.Abs(eng_spd_post_usfht * ToRpm - optimalRPM) < Mathf.Abs(engSpd * ToRpm - optimalRPM) || engSpd * ToRpm > 0.99f * redline_rpm) && gear > 0 && gear < gearRatio.Length-1 && !handbrake && autoshift_t > shift_speed)
        {
            gear++;
            autoshift_t = 0;
        }
        else if(Mathf.Abs(eng_spd_post_dsfht * ToRpm - optimalRPM) < Mathf.Abs(engSpd * ToRpm - optimalRPM) && !handbrake && eng_spd_post_dsfht < 1.1f * redline_rpm / ToRpm && autoshift_t > shift_speed)
        {
            gear--;
            autoshift_t = 0;
        }
        //Debug.Log(optimalRPM);
    }

    void CameraPositioner()
    {
        Vector3 pos = CamPosHandler.FromCamPos(camPos[camIndex], 0);
        Vector3 rot = CamPosHandler.FromCamPos(camPos[camIndex], 1);

        if(camIndex == 0)
        {
            if(pos == Vector3.zero) pos = new Vector3(0f, camMoveCoeff.y * height, -camMoveCoeff.x * wheelbase / 2);
            if(rot == Vector3.zero) rot = new Vector3(10f, 0f, 0f);
        }

        cam.transform.localPosition = pos;
        cam.transform.localEulerAngles = rot;
    }

    void UI_manager()
    {
        basicText.text = ((1-surfaceInterp.z)*100).ToString("F0") + "% " + surfaces[(int)surfaceInterp.x].name + "   |   " + (surfaceInterp.z*100).ToString("F0") + "% " + surfaces[(int)surfaceInterp.y].name;

        //Pane Central
        for(int i=0; i<tireImg.Length; i++)
        {
            Color green;
            ColorUtility.TryParseHtmlString("#00DE0A", out green);
            green.a = 0.5f;
            Color yellow;
            ColorUtility.TryParseHtmlString("#FAB500", out yellow);
            yellow.a = 0.55f;

            Color col = Color.white;
            float val = 0;

            if(tireDisplayMode == 0 && !float.IsNaN(gripScaling[i]))
            {
                val = (gripScaling[i] <= 1) ? gripScaling[i] : 2 - gripScaling[i];
                val = 100 * Mathf.Clamp01(val);
                col = (gripScaling[i] <= 1) ? green : yellow;
            }

            tireImg[i].color = col;
            tireImg[i].gameObject.transform.GetChild(0).GetComponent<TMP_Text>().text = val.ToString("F0");

            if (i < 2)
            {
                Vector3 rot = tireDirImg[i].transform.rotation.eulerAngles;
                tireDirImg[i].transform.rotation = Quaternion.Euler(new Vector3(rot.x, rot.y, -splitSteerAngle[i]));
            }
        }

        //Pane Left
        speedText.text = (localVel.magnitude * ToKph).ToString("F1") + " km/h";
        string gr = gear + "th";
        if(gear == -1) gr = "R";
        if(gear == 0) gr = "N";
        if(gear == 1) gr = "1st";
        if(gear == 2) gr = "2nd";
        if(gear == 3) gr = "3rd";
        gearText.text = (is_EV) ? ((engineOn) ? ((gear == 0) ? "D" : "R") : "OFF") : gr;
        rpmText.text = Mathf.Abs(engineSpeed[5] * ToRpm).ToString("F0") + " rpm";
        rpmSlider.value = (is_EV) ? (engineSpeed[5] * ToRpm) / rated_rpm : (engineSpeed[5] * ToRpm) / redline_rpm;
        Color white;
        ColorUtility.TryParseHtmlString("#FFFFFF", out white);
        white.a = 0.5f;
        Color red;
        ColorUtility.TryParseHtmlString("#FF4142", out red);
        red.a = 0.5f;
        Color clr = (!is_EV && engineSpeed[5] * ToRpm >= optimalRPM) ? red : white;
        rpmSlider.transform.Find("Fill Area/Fill").GetComponent<Image>().color = clr;

        //Pane Right
        throttleSlider.value = throttle;
        brakeSlider.value = brake;
        float bg_width = 45;
        float scaling = 0.5f * bg_width / (g * 1.5f * brakeTarget_g);
        gBall.transform.localPosition = new Vector3(Mathf.Clamp(-trueAccel.x * scaling, -bg_width/2.1f, bg_width/2.1f), Mathf.Clamp(-trueAccel.z * scaling, -bg_width/2.1f, bg_width/2.1f), 0);
        gText.text = (trueAccel.magnitude / g).ToString("F2") + " g";

        //Info Panel
        indicator.anchoredPosition = new Vector2(0, 40 - 9.8f * infoIndex.y);
        infoText[0].text = "Tab \n";
        infoText[1].text = "";
        if(infoIndex.x == 0)
        {
            infoMax.y = 8;
            infoText[1].text += "SETUP \n";

            infoText[0].text += "Vehicle \n";
            infoText[1].text += (!savedData.loaderIgnore) ? carName + "\n" : "<i>" + carName + "</i>" + "\n";

            infoText[0].text += "Front ARB \n";
            string sign1 = (extra_ARB[0] > 0) ? "+" : "";
            infoText[1].text += sign1 + extra_ARB[0].ToString("F2") + "\n";

            infoText[0].text += "Rear ARB \n";
            string sign2 = (extra_ARB[1] > 0) ? "+" : "";
            infoText[1].text += sign2 + extra_ARB[1].ToString("F2") + "\n";

            infoText[0].text += "Brake Bias \n";
            infoText[1].text += brakeBias_f.ToString("F2") + " front \n";

            infoText[0].text += "Aero Balance \n";
            infoText[1].text += aeroBalance_f.ToString("F2") + " front \n";

            infoText[0].text += "Locked Differential \n";
            infoText[1].text += lockDifferential + "\n";

            infoText[0].text += "Autoshifter \n";
            infoText[1].text += autoshift + "\n";
        }
        else if(infoIndex.x == 1)
        {
            infoMax.y = 6;
            infoText[1].text += "CIRCUIT \n";

            infoText[0].text += "Circuit \n";
            infoText[1].text += circuit_name + "\n";

            infoText[0].text += "Surface 1 \n";
            infoText[1].text += surfaces[(int)surfaceInterp.x].name + "\n";

            infoText[0].text += "Surface 2 \n";
            infoText[1].text += surfaces[(int)surfaceInterp.y].name + "\n";

            infoText[0].text += "Surface Mixing \n";
            infoText[1].text += surfaceInterp.z.ToString("F1") + "\n";

            infoText[0].text += "Tire Groove \n";
            string sign = (extra_tire_groove >= 0) ? "+" : "";
            infoText[1].text += base_tire_groove.ToString("F1") + " " + sign + extra_tire_groove.ToString("F1") + " = " + (base_tire_groove + extra_tire_groove).ToString("F1");
        
            if(infoIndex.y == 1 && circuits[circuit_nr].license!=null && circuits[circuit_nr].license_lines!=0)
            {
                track_license.SetActive(true);
                track_license.transform.Find("Info").GetComponent<TMP_Text>().text = GetFirstNLines(circuits[circuit_nr].license, circuits[circuit_nr].license_lines);
            }
            else
            {
                track_license.SetActive(false);
            }
        }
    }

    void ContinuousUI()
    {
        Vector2 panelPos;
        Vector2 ancPos = infoPanelObj.GetComponent<RectTransform>().anchoredPosition;
        if(infoIndex.z == 0)
        {
            upPanelObj.SetActive(true);
            upPanelObj.transform.GetChild(0).GetComponent<TMP_Text>().text = "Y";
            panelPos = new Vector2(0, -120f);
        }
        else
        {
            upPanelObj.SetActive(false);
            panelPos = new Vector2(0, -91.5f + 9.9f*infoMax.y);
        }
        float add = (infoIndex.z == 0) ? 0f : 1.5f;
        Vector2 target;
        float spd = 0;
        if((infoIndex.z == 0 && ancPos.y > panelPos.y) || (infoIndex.z == 1 && ancPos.y < panelPos.y))
        {
            target = new Vector2(panelPos.x, panelPos.y + add * Mathf.Abs(panelPos.y));
            spd = 0.1f;
        }
        else
        {
            target = panelPos;
            spd = 0.3f;
        }
        infoPanelObj.GetComponent<RectTransform>().anchoredPosition = Vector2.Lerp(infoPanelObj.GetComponent<RectTransform>().anchoredPosition, target, spd);
    }

    void LapTimer()
    {    
        float newLapDelay = 4;
        lapText.text = (thisLap > newLapDelay || prevLap[0] < 0) ? TimeToString(thisLap) : (prevLap[0] > 1) ? TimeToString(prevLap[0]) : "--:--.--";
        
        int lap = 0;
        if(thisLap < newLapDelay) lap = 1;
        pbText.text = (prevLap[lap] > 1) ? TimeToString(prevLap[lap]) : "--:--.--";
        pbText.text += "\n";

        float best = PlayerPrefs.GetFloat("best_lap_" + circuit_name + "_" + surfaces[(int)surfaceInterp.x].name + "_" + carName);
        pbText.text += (best > 1) ? TimeToString(best) : "--:--.--";

        lapConditionText.text = "On " + surfaces[(int)surfaceInterp.x].name;

        if (resetTimes)
        {
            resetTimes = false;
            thisLap = -1;
            prevLap[0] = 0;
            prevLap[1] = 0;
            PlayerPrefs.SetFloat("best_lap_" + circuit_name + "_" + surfaces[(int)surfaceInterp.x].name + "_" + carName, 0f);
        }
    }

    string TimeToString(float time)
    {
        if(time <= 0) return "NaN";
        
        int min = (int)time / 60;
        int sec = 10 * (int)(time - min*60) / 10;
        int deci = 10 * (int)((time - min*60 - sec) * 1000) / 10;

        string s = (sec < 10) ? "0" : "";
        s += sec.ToString();
        string d = (deci < 100) ? ((deci < 10) ? "00" : "0") : "";
        d += deci.ToString();
        
        return min.ToString() + ":" + s + "." + d;
    }

    void OnTriggerEnter(Collider other)
    {
        if(other.gameObject.tag == "Midway")
        {
            midway_lap = true;
        }
        
        if(other.gameObject.tag == "Finish" && midway_lap)
        {
            float best = PlayerPrefs.GetFloat("best_lap_" + circuit_name + "_" + surfaces[(int)surfaceInterp.x].name + "_" + carName);
            if(thisLap > 0 && (best > thisLap || best <= 0))
            {
                PlayerPrefs.SetFloat("best_lap_" + circuit_name + "_" + surfaces[(int)surfaceInterp.x].name + "_" + carName, thisLap);
            }
            
            prevLap[1] = prevLap[0];
            prevLap[0] = thisLap;
            thisLap = 0;
            midway_lap = false;
        }
    }

    void VisualEffects()
    {   
        for(int i=0; i<4; i++)
        {   
            Vector3 pos = new Vector3(0, tireDiam/2, 0);

            if(i < 2)
            {
                pos += new Vector3(0, 0, wheelbase/2);
            }
            else
            {
                pos += new Vector3(0, 0, -wheelbase/2);
            }
            if(i % 2 == 0)
            {
                pos += new Vector3(-trackwidth/2, 0, 0);
            }
            else
            {
                pos += new Vector3(trackwidth/2, 0, 0);
            }
            tireFumes[i].gameObject.transform.localPosition = pos;

            float threshold = 1.23f;
            if(gripScaling[i] > threshold && (localVel.magnitude > 10 || wheelTorque[i] > 50))
            {
                tireFumes[i].Play();
            }
            else
            {
                tireFumes[i].Stop();
            }
        }
    }

    void ChangeTrack(string trackname)
    {
        //Find track
        int index = -1;
        for(int i=0; i<circuits.Length; i++)
        {
            if(trackname == circuits[i].name)
            {
                index = i;
            }
        }
        if(index < 0) return;
        circuit_nr = index;
        circuit_name = circuits[index].name;

        //Secure trackside camera, before continuing track change
        this.GetComponent<TrackCamera>().SecureCam();
    }

    public void ContinueChangeTrack(){
        //Erase Time
        prevLap[1] = 0;
        prevLap[0] = 0;
        thisLap = -1;
        midway_lap = false;

        //Change Track
        if(circuit_obj != null) UnityEngine.Object.Destroy(circuit_obj);
        circuit_obj = UnityEngine.Object.Instantiate(circuits[circuit_nr].obj);

        //Move vehicle to spawnpoint
        if(!rb.isKinematic) rb.linearVelocity = Vector3.zero;
        if(!rb.isKinematic) rb.angularVelocity = Vector3.zero;
        this.transform.parent = circuit_obj.transform.GetChild(0).transform;
        this.transform.localPosition = Vector3.zero;
        this.transform.localRotation = Quaternion.Euler(Vector3.zero);
        this.transform.parent = null;

        VehicleSetUp();
        this.GetComponent<TrackCamera>().UnsecureCam();
    }

    Surface InterpolateSurface(Vector3 interp, float groove, bool canSwapInterp)
    {
        Surface surf = new Surface();

        //Check which surface has higher grip
        if(surfaces[(int)interp.x].D < surfaces[(int)interp.y].D)
        {
            float temp = interp.y;
            interp.y = interp.x;
            interp.x = temp;

            if (canSwapInterp)
            {
                surfaceInterp.x = interp.x;
                surfaceInterp.y = interp.y;
            }
        }
        if(interp.x == interp.y) return surfaces[(int)interp.x];

        //Interpolate grip
        groove = Mathf.Clamp01(groove);
        float threshold = 0.5f;
        float lerp = interp.z;
        if(interp.z > threshold)
        {
            lerp -= groove * Mathf.Abs(interp.z - threshold);
        }
        else
        {
            lerp += groove * Mathf.Abs(interp.z - threshold);
        }

        surf.B = Mathf.Lerp(surfaces[(int)interp.x].B, surfaces[(int)interp.y].B, lerp);
        surf.C = Mathf.Lerp(surfaces[(int)interp.x].C, surfaces[(int)interp.y].C, lerp);
        surf.D = Mathf.Lerp(surfaces[(int)interp.x].D, surfaces[(int)interp.y].D, lerp);
        surf.E = Mathf.Lerp(surfaces[(int)interp.x].E, surfaces[(int)interp.y].E, lerp);

        surf.name = "Not-Lerp " + (1-lerp).ToString("F2") + "\n" + surfaces[(int)interp.x].name + " " + (1-interp.z).ToString("F2") + ", " + surfaces[(int)interp.y].name + " " + interp.z.ToString("F2");

        //Interpolate sound
        if(surfaces[(int)interp.x].tire_noise == surfaces[(int)interp.y].tire_noise)
        {
            surf.baseVol_tire = Mathf.Lerp(surfaces[(int)interp.x].baseVol_tire, surfaces[(int)interp.y].baseVol_tire, interp.z);
            surf.volMultiplier_tire = Mathf.Lerp(surfaces[(int)interp.x].volMultiplier_tire, surfaces[(int)interp.y].volMultiplier_tire, interp.z);
            surf.basePitch_tire = Mathf.Lerp(surfaces[(int)interp.x].basePitch_tire, surfaces[(int)interp.y].basePitch_tire, interp.z);
            surf.pitchMultiplier_tire = Mathf.Lerp(surfaces[(int)interp.x].pitchMultiplier_tire, surfaces[(int)interp.y].pitchMultiplier_tire, interp.z);
            surf.tire_noise = surfaces[(int)interp.x].tire_noise;
        }
        else
        {
            int index = (int)interp.x;
            if(interp.z > threshold/2)
            {
                index = (int)interp.y;
            }

            surf.baseVol_tire = surfaces[index].baseVol_tire;
            surf.volMultiplier_tire = surfaces[index].volMultiplier_tire;
            surf.basePitch_tire = surfaces[index].basePitch_tire;
            surf.pitchMultiplier_tire = surfaces[index].pitchMultiplier_tire;
            surf.tire_noise = surfaces[index].tire_noise;
        }

        return surf;
    }

    void BounceProtocol(bool active, float bounceSpeed = 1)
    {
        if(currentShell==null) return;
        
        if (!active)
        {
            bounce_angle.x = -1;
            return;
        }

        if(bounce_angle.x < -0.4f) bounce_angle.y = 1;
        if(bounce_angle.x >= 0.65f * Mathf.PI) bounce_angle.y = -1;
        bounce_angle.x += Time.deltaTime * bounceSpeed * bounce_angle.y;
        Debug.Log(bounce_angle);

        var sh = currentShell.GetComponent<ShellHandler>();
        Vector3 cubeScale = shells[shellNr].cubeScale;
        Vector3 scale = new Vector3(cubeScale.x * trackwidth * (0.8f + Mathf.Cos(bounce_angle.x)/4.5f), cubeScale.y * (height - clearance) * (0.85f + Mathf.Sin(bounce_angle.x)/3f), cubeScale.z * wheelbase);

        sh.ScaleShell(scale, justScale: true);
    }

    public string GetFirstNLines(TextAsset asset, int lineCount)
    {
        if (asset == null || lineCount <= 0) return string.Empty;

        StringBuilder sb = new StringBuilder();

        using (StringReader reader = new StringReader(asset.text))
        {
            string line;
            int count = 0;

            while ((line = reader.ReadLine()) != null && count < lineCount)
            {
                sb.AppendLine(line);
                count++;
            }
        }

        return sb.ToString();
    }

    public void PauseGame()
    {
        Time.timeScale = 0;
        pauseMenu.SetActive(true);
        PauseSounds();
    }

    public void ResumeGame()
    {
        Time.timeScale = 1;
        pauseMenu.SetActive(false);
    }

    public void Escape()
    {
        Time.timeScale = 1;
        SceneManager.LoadScene("Editor");
    }

    float ExpVol(float vol)
    {
        if(vol<=0.5f) return vol;
        return Mathf.Pow(vol + 0.5f, 4) - 0.5f;
    }
}