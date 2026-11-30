using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.PlayerLoop;
using UnityEngine.UI;
using TMPro;
using System.Globalization;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using System.Runtime.Serialization.Formatters;
using UnityEditor;

[System.Serializable]
public class Music
{
    public AudioClip audio;
    public int time;
    public float volume;
    public string title;
    public string author;
}

public class EditorScript : MonoBehaviour
{
    public float note_time;
    public float note_lerp;
    
    [Header("Refferences")]
    public VehicleDynamics car;
    public Transform camAnchor;
    public Slider volSlide;
    public TMP_Text[] volText = new TMP_Text[2];
    public Slider zoomSlide;
    public Slider turnSlide;
    public GameObject[] tabButtons;
    public GameObject[] tabObjs;
    public GameObject blockPanel;
    public GameObject saveMenu;
    public TMP_Text saveText;
    public GameObject loadMenu;
    public TMP_Dropdown selectLoad;
    public TMP_Text description;
    public TMP_Text[] songText = new TMP_Text[2];
    public RectTransform note;
    public AudioSource musicPlayer;
    public Music[] songs;
    public TMP_Text pauseText;

    [Header("Chassis & Mass")]
    public TMP_InputField carName;
    public TMP_InputField wheelbase;
    public TMP_InputField trackwidth;
    public TMP_InputField height;
    public TMP_InputField sprungMass;
    public TMP_InputField COGx;
    public TMP_InputField COGy;
    public TMP_InputField COGz;
    public TMP_InputField maxSteerAngle;
    public TMP_InputField steerMaxNerf;
    public TMP_InputField ackermann_percent;

    [Header("Tire & Suspension")]
    public TMP_InputField tireDiam;
    public TMP_InputField tire_k;
    public TMP_InputField tire_damp;
    public TMP_InputField rolling_resistance;
    public TMP_InputField track_tire;
    public TMP_InputField base_tire_groove;
    public TMP_InputField clearance;
    public TMP_Dropdown frame;
    public GameObject sprungObj;
    public TMP_InputField wheelMass;
    public TMP_InputField[] fq = new TMP_InputField[2];
    public TMP_Text[] wheelRate = new TMP_Text[2];
    public TMP_InputField rollGradient;
    public TMP_Text[] ARB_k = new TMP_Text[2];
    public TMP_InputField[] extra_ARB = new TMP_InputField[2];
    public TMP_InputField antiDive;
    public TMP_InputField antiLift;
    public TMP_InputField ratioDamp_c;
    public TMP_InputField ratioDamp_r;

    [Header("Torque")]
    public GameObject ICE;
    public TMP_Dropdown engineType;
    public TMP_InputField peakPower;
    public TMP_Text powerText;
    public TMP_Text powerEq;
    public TMP_InputField highRpm;
    public TMP_Text highRpmText;
    public TMP_InputField lowRpm;
    public TMP_InputField engFric;
    public TMP_InputField engInert;
    public TMP_InputField finalDrive;
    public TMP_InputField reverseRatio;
    public TMP_InputField gearRatio;
    public TMP_Dropdown gears;
    public TMP_Dropdown drive;
    public TMP_Dropdown lockDifferential;
    public TMP_InputField brakeTarget;
    public TMP_InputField[] brakeBias = new TMP_InputField[2];

    [Header("Aero & SFX")]
    public TMP_InputField Cd;
    public TMP_InputField ratio_LD;
    public TMP_InputField frontalAreaOverride;
    public TMP_InputField[] aeroBalance = new TMP_InputField[2];
    public TMP_InputField[] aero_sensitivity = new TMP_InputField[2];
    public TMP_Dropdown renderShell;
    public TMP_Dropdown engSoundLayer;
    public TMP_InputField[] engVol = new TMP_InputField[2];
    public TMP_InputField[] engPitch = new TMP_InputField[2];
    public GameObject engGainObj;
    public TMP_InputField[] gearVol = new TMP_InputField[2];
    public TMP_InputField[] gearPitch = new TMP_InputField[2];
    public TMP_Text gearGainText;
    
    //Private
    CarData data;
    CarData[] revertData = new CarData[3];
    [HideInInspector] public static string loadCarOnStart;
    Vector3 defaultCamPos;
    float defaultCamFOV;
    Transform camObj;
    float zoom = 1;
    float turn = 0;
    int tab;
    int gearNow;
    int layerNow;
    float waitTime = -1;
    bool playEngine;
    bool playGears;
    float engFactor;
    float gearFactor;
    int songCnt;
    Vector3 note_y; //x is initial y pos; y is sign of bounce; z is timer
    
    void Start()
    {
        //Cam and UI
        camObj = camAnchor.GetChild(0);
        defaultCamPos = camObj.localPosition;
        defaultCamFOV = camObj.GetComponent<Camera>().fieldOfView;
        zoomSlide.value = 1;
        turnSlide.value = 0;
        volSlide.value = PlayerPrefs.GetInt("SFX Volume", 40);
        TabButton(0);
        blockPanel.SetActive(false);
        saveMenu.SetActive(false);
        loadMenu.SetActive(false);
        songs = ShuffleMusic(songs);
        note_y.x = note.anchoredPosition.y;
        note_y.y = 1;
        note_y.z = note_time;

        //Shell
        renderShell.ClearOptions();
        List<string> shellNames = new List<string>();
        shellNames.Add("no shell");
        for(int i=0; i<car.shells.Length; i++)
        {
            shellNames.Add(car.shells[i].shellName);
        }
        renderShell.AddOptions(shellNames);

        //Vehicle
        string name = (loadCarOnStart != null && loadCarOnStart != "") ? loadCarOnStart : "base_car";
        data = FileHandler.LoadCar(name);
        revertData[0] = data;
        ToEditor(data);
        UpdateVehicle(data);
        ChangeDescription("shellName");
    }

    void Update()
    {
        ScaleCamera(data);
        HandleUI();
        MenuMusic();

        if(waitTime>0) waitTime -= Time.deltaTime;

        //Play Engine
        EngineAndGear();
    }

    void UpdateVehicle(CarData data)
    {
        car.FromCarData("", data);
    }

    void ScaleCamera(CarData data)
    {
        //Radius
        float now_scale = Mathf.Sqrt(Mathf.Pow(float.Parse(data.wheelbase, CultureInfo.InvariantCulture)/2, 2) + Mathf.Pow(float.Parse(data.trackwidth, CultureInfo.InvariantCulture)/2, 2));
        float scaling = now_scale / 1.5838f;

        //Height
        float height_scale = float.Parse(data.height, CultureInfo.InvariantCulture) / 1.19f;
        height_scale = 1;

        //Apply scaling
        camObj.localPosition = Vector3.Lerp(camObj.localPosition, new Vector3(defaultCamPos.x * scaling, defaultCamPos.y * height_scale, defaultCamPos.z * scaling), 0.3f);

        //Turn camera
        camAnchor.localRotation = Quaternion.Lerp(camAnchor.localRotation, Quaternion.Euler(new Vector3(0, turn, 0)), 0.3f);

        //Zoom camera
        camObj.GetComponent<Camera>().fieldOfView = Mathf.Lerp(camObj.GetComponent<Camera>().fieldOfView, defaultCamFOV / zoom, 0.3f);
    }

    void HandleUI()
    {
        zoom = zoomSlide.value;
        turn = turnSlide.value * -450;
        volText[0].text = volText[1].text = "Vol " + volSlide.value.ToString();
        PlayerPrefs.SetInt("SFX Volume", (int)volSlide.value);

        Color blue = Color.blue;
        ColorUtility.TryParseHtmlString("#006CC8", out blue);
        blue.a = 0.55f;
        Color gray = Color.blue;
        ColorUtility.TryParseHtmlString("#282828", out gray);
        gray.a = 0.45f;
        for(int i=0; i<tabButtons.Length; i++)
        {
            if(i == tab)
            {
                tabButtons[i].GetComponent<Image>().color = blue;
            }
            else
            {
                tabButtons[i].GetComponent<Image>().color = gray;
            }
        }
    }

    public void TabButton(int index)
    {
        tab = index;
        for(int i=0; i<tabObjs.Length; i++)
        {
            if(i == tab)
            {
                tabObjs[i].SetActive(true);
            }
            else
            {
                tabObjs[i].SetActive(false);
            }
        }
    }

    void EngineAndGear()
    {
        //Engine
        if (playEngine)
        {
            engFactor += Time.deltaTime / 3.5f; 
        }
        else
        {
            float lerp = 0.015f;
            engFactor = Mathf.Lerp(engFactor, 0, lerp);
            if(engFactor<2*lerp) engFactor = 0;
        }
        if(engFactor>=1) playEngine = false;
        int bound = (engSoundLayer.value == engSoundLayer.options.Count-1) ? engSoundLayer.options.Count-1 : 1;
        for(int i=0; i<bound; i++)
        {
            if(data.is_EV) break;
            if(bound == 1) i = engSoundLayer.value;
            float vol_e = data.engineGain[i].x + 1.1f*data.engineGain[i].y * engFactor;
            float pitch_e = data.engineGain[i].z + 1.1f*data.engineGain[i].w * engFactor;

            if(engFactor==0) vol_e = 0;

            car.engineSound[i].volume = Mathf.Lerp(car.engineSound[i].volume, vol_e, 1.1f) * car.sfx_volume / 6.5f;
            car.engineSound[i].pitch = Mathf.Lerp(car.engineSound[i].pitch, pitch_e, 1.1f);
        }
        for(int i=0; i<car.engineSound.Length; i++)
        {
            if(engSoundLayer.value != engSoundLayer.options.Count-1 && engSoundLayer.value != i) car.engineSound[i].volume = 0;
        }

        //Gearbox
        if (playGears)
        {
            gearFactor += Time.deltaTime / 4.5f; 
        }
        else
        {
            float lerp = 0.005f;
            gearFactor = Mathf.Lerp(gearFactor, 0, lerp);
            if(gearFactor<2*lerp) gearFactor = 0;
        }
        if(gearFactor>=1) playGears = false;
        float vol_g = data.gearGain.x + 1.1f*data.gearGain.y * gearFactor;
        float pitch_g = data.gearGain.z + 1.1f*data.gearGain.w * gearFactor;
        if(gearFactor==0) vol_g = 0;

        car.gearSound.volume = Mathf.Lerp(car.gearSound.volume, vol_g, 1.1f) * car.sfx_volume / 6.5f;
        car.gearSound.pitch = Mathf.Lerp(car.gearSound.pitch, pitch_g, 1.1f);
    }

    //Set editor values from given car data
    public void ToEditor(CarData newData)
    {      
        if(newData == null) return;
        carName.text = newData.carName;
        
        //Chassis & Mass
        wheelbase.text = newData.wheelbase;
        trackwidth.text = newData.trackwidth;
        height.text = newData.height;
        sprungMass.text = newData.sprungMass;
        COGx.text = newData.COG[0];
        COGy.text = newData.COG[1];
        COGz.text = newData.COG[2];
        maxSteerAngle.text = newData.maxSteerAngle;
        steerMaxNerf.text = newData.steerMaxNerf;
        ackermann_percent.text = Round(newData.ackermann_percent, 1, modifier: 100);

        //Tire & Suspension
        tireDiam.text = newData.tireDiam;
        tire_k.text = Round(newData.tire_k, 2, modifier: 0.001f);
        tire_damp.text = newData.tire_damp;
        rolling_resistance.text = newData.rolling_resistance;
        track_tire.text = newData.track_tire;
        base_tire_groove.text = newData.base_tire_groove;
        clearance.text = newData.clearance;
        frame.value = (newData.unsprungFrame) ? 1 : 0;
        sprungObj.SetActive(!newData.unsprungFrame);
        wheelMass.text = newData.wheelMass;
        rollGradient.text = newData.rollGradient;
        for(int i=0; i<2; i++)
        {
            fq[i].text = newData.fq[i];
            string add = "";
            float ext_arb;
            float.TryParse(newData.extra_ARB[i], NumberStyles.Float, CultureInfo.InvariantCulture, out ext_arb);
            if(newData.extra_ARB[i] != null && newData.extra_ARB[i] != "") add = (ext_arb > 0) ? "+" : "";
            extra_ARB[i].text = add + Round(newData.extra_ARB[i], 1, modifier: 100);
        }
        antiDive.text = Round(newData.antiDive, 1, modifier: 100);
        antiLift.text = Round(newData.antiLift, 1, modifier: 100);
        ratioDamp_c.text = newData.ratioDamp_c;
        ratioDamp_r.text = newData.ratioDamp_r;

        //Torque
        engineType.value = (newData.is_EV) ? 1 : 0;
        if (newData.is_EV)
        {
            ICE.SetActive(false);
        }
        else
        {
            ICE.SetActive(true);
        }
        powerText.text = (newData.is_EV) ? "kW" : "hp";
        peakPower.text = (newData.is_EV) ? newData.kw_power : newData.horsepower;
        string eq = "";
        float pow;
        if(newData.is_EV && newData.kw_power!=null && newData.kw_power != "")
        {
            float.TryParse(newData.kw_power, NumberStyles.Float, CultureInfo.InvariantCulture, out pow);
            eq = (pow / car.ToKw).ToString("F1") + " hp";
        }
        else if(!newData.is_EV && newData.horsepower!=null && newData.horsepower != "")
        {
            float.TryParse(newData.horsepower, NumberStyles.Float, CultureInfo.InvariantCulture, out pow);
            eq = (pow * car.ToKw).ToString("F1") + " kW";
        }
        powerEq.text = "Equivalent to " + eq;
        highRpmText.text = (newData.is_EV) ? "Rated Speed" : "Redline";
        highRpm.text = (newData.is_EV) ? newData.rated_rpm : newData.redline_rpm;
        lowRpm.text = newData.idle_rpm;
        engFric.text = newData.engine_friction;
        engInert.text = newData.engine_inertia;
        finalDrive.text = newData.finalDrive;
        reverseRatio.text = newData.reverseRatio;
        gears.ClearOptions();
        List<string> gearOptions = new List<string>();
        if (!newData.is_EV)
        {
            for(int i=0; i<newData.gearRatio.Length-1; i++)
            {
                gearOptions.Add(i+1 + "  |  " + newData.gearRatio[i+1]);
            }
            gears.AddOptions(gearOptions);
            gears.value = gearNow;
            UpdateGear();
        }
        if(newData.drive == driveType.FWD) drive.value = 0;
        if(newData.drive == driveType.RWD) drive.value = 1;
        if(newData.drive == driveType.EWD) drive.value = 2;
        if(newData.drive == driveType.AWD) drive.value = 3;
        lockDifferential.value = 0;
        if(newData.lockDifferential) lockDifferential.value = 1;
        brakeTarget.text = newData.brakeTarget_g;
        brakeBias[0].text = Round(newData.brakeBias_f, 1, modifier: 100);
        float bb;
        float.TryParse(newData.brakeBias_f, NumberStyles.Float, CultureInfo.InvariantCulture, out bb);
        if(newData.brakeBias_f!=null && newData.brakeBias_f!="") brakeBias[1].text = Round((1 - bb).ToString("F2"), 1, modifier: 100);
        
        //Aero & SFX
        Cd.text = newData.cd;
        ratio_LD.text = newData.ratio_LD;
        frontalAreaOverride.text = newData.frontalAreaOverride;
        aeroBalance[0].text = Round(newData.aeroBalance_f, 1, modifier: 100);
        float ab;
        float.TryParse(newData.aeroBalance_f, NumberStyles.Float, CultureInfo.InvariantCulture, out ab);
        if(newData.aeroBalance_f!=null && newData.aeroBalance_f!="") aeroBalance[1].text = Round((1 - ab).ToString("F2"), 1, modifier: 100);
        aero_sensitivity[0].text = newData.aero_sensitivity[0];
        aero_sensitivity[1].text = newData.aero_sensitivity[1];
        int indx = car.FindShellByName(newData.shellName) + 1;
        renderShell.value = (indx >= 0) ? indx : 0;
        if (!newData.is_EV)
        {
            engGainObj.SetActive(true);
            UpdateEngSound();
        }
        else
        {
            engGainObj.SetActive(false);
        }
        gearGainText.text = (!newData.is_EV) ? "Gearbox Sound" : "Engine Sound";
        gearVol[0].text = newData.gearGain.x.ToString("F3");
        gearVol[1].text = newData.gearGain.y.ToString("F3");
        gearPitch[0].text = newData.gearGain.z.ToString("F3");
        gearPitch[1].text = newData.gearGain.w.ToString("F3");

        Debug.Log(newData.gearGain);
        UpdateEditorInfo();
    }

    public void UpdateEditorInfo() //for non-sizing auxiliary variables such as the wheel rate
    {
        for(int i=0; i<2; i++){
            string add = (i<1) ? "F:   " : "R:   ";
            wheelRate[i].text = add + (car.wheelRate[i] / 1000).ToString("F2");
            ARB_k[i].text = add + (car.ARB_k[i] / ((1 + car.extra_ARB[i]) * 1000)).ToString("F2");
        }
    }

    //Collect car data from editor
    CarData FromEditor()
    {
        if(waitTime > 0) return null;
        
        CarData newData = new CarData();
        int dig = 2;
        newData.carName = carName.text;
        newData.steerSpeed = data.steerSpeed;
        newData.steerSpeedNerf = data.steerSpeedNerf;

        //Chassis & Mass
        newData.wheelbase = Round(wheelbase.text, dig, 0.1f, 10f);
        float past_clear;
        float.TryParse(revertData[0].clearance, NumberStyles.Float, CultureInfo.InvariantCulture, out past_clear);
        newData.trackwidth = Round(trackwidth.text, dig, 0.1f, 10f + past_clear);
        newData.height = Round(height.text, dig, 0.1f, 10f);
        newData.sprungMass = Round(sprungMass.text, 2);
        float tw, h, wb;
        float.TryParse(newData.trackwidth, NumberStyles.Float, CultureInfo.InvariantCulture, out tw);
        float.TryParse(newData.height, NumberStyles.Float, CultureInfo.InvariantCulture, out h);
        float.TryParse(newData.wheelbase, NumberStyles.Float, CultureInfo.InvariantCulture, out wb);
        newData.COG[0] = Round(COGx.text, dig, -tw/2, tw/2);
        newData.COG[1] = Round(COGy.text, dig, 0f, h);
        newData.COG[2] = Round(COGz.text, dig, -wb/2, wb/2);
        newData.maxSteerAngle = Round(maxSteerAngle.text, dig);
        newData.steerMaxNerf = Round(steerMaxNerf.text, dig);
        newData.ackermann_percent = Round(ackermann_percent.text, 1, -2f, 2f, 0.01f);

        //Tire & Suspension
        newData.tireDiam = Round(tireDiam.text, dig, 0.1f, 2f);
        newData.tire_k = Round(tire_k.text, dig, 15000f, 500000f, 1000f);
        newData.tire_damp = Round(tire_damp.text, dig, 10f, 200f);
        newData.rolling_resistance = Round(rolling_resistance.text, 3, 0f, 0.1f);
        newData.track_tire = Round(track_tire.text, dig, 0, 1);
        newData.base_tire_groove = Round(base_tire_groove.text, dig, 0, 0.5f);
        newData.clearance = Round(clearance.text, dig, 0.07f, 3f);
        if(newData!=null && newData.clearance!="" && revertData[0]!=null && revertData[0].clearance != "")
        {
            float clear;
            float.TryParse(newData.clearance, NumberStyles.Float, CultureInfo.InvariantCulture, out clear);
            float add = clear - past_clear;
            newData.height = (h + add).ToString("F2");
        }
        float mass;
        float.TryParse(newData.sprungMass, NumberStyles.Float, CultureInfo.InvariantCulture, out mass);
        newData.unsprungFrame = frame.value == 1;
        sprungObj.SetActive(frame.value == 0);
        newData.wheelMass = Round(wheelMass.text, dig, mass / 70, 0.25f * mass);
        newData.rollGradient = Round(rollGradient.text, dig);
        for(int i=0; i<2; i++)
        {
            newData.fq[i] = Round(fq[i].text, dig, 0.5f, 3.5f);
            newData.extra_ARB[i] = Round(extra_ARB[i].text, dig, -1f, 2f, 0.01f);
        }
        newData.antiDive = Round(antiDive.text, dig, 0, 1, 0.01f);
        newData.antiLift = Round(antiLift.text, dig, 0, 1, 0.01f);
        newData.ratioDamp_c = Round(ratioDamp_c.text, dig, 0, 1);
        newData.ratioDamp_r = Round(ratioDamp_r.text, dig, 0, 1);

        //Torque
        newData.is_EV = engineType.value == 1;
        newData.kw_power = (newData.is_EV) ? Round(peakPower.text, dig, 1, 100000) : "0";
        newData.rated_rpm = (newData.is_EV) ? Round(highRpm.text, dig, 1, 100000) : "0";
        newData.horsepower = (!newData.is_EV) ? Round(peakPower.text, dig, 1, 100000) : "0";
        newData.redline_rpm = (!newData.is_EV) ? Round(highRpm.text, dig, 1, 100000) : "0";
        newData.idle_rpm = (!newData.is_EV) ? Round(lowRpm.text, dig, 1, 100000) : "0";
        newData.engine_friction = (!newData.is_EV) ? Round(engFric.text, 3, 0, 10) : "0";
        newData.engine_inertia = Round(engInert.text, 3, 0, 100);
        newData.finalDrive = Round(finalDrive.text, dig, 0.1f, 100);
        newData.reverseRatio = Round(reverseRatio.text, dig, -100, 0.1f);
        if (!newData.is_EV)
        {
            gearNow = gears.value;
            newData.gearRatio = data.gearRatio;
            if(newData.gearRatio==null || newData.gearRatio.Length < 2) newData.gearRatio = new string[2];
            newData.gearRatio[gearNow+1] = Round(gearRatio.text, dig, 0.01f, 100f);
        }
        else
        {
            newData.gearRatio = new string[0];
        }
        if(drive.value == 0) newData.drive = driveType.FWD;
        if(drive.value == 1) newData.drive = driveType.RWD;
        if(drive.value == 2) newData.drive = driveType.EWD;
        if(drive.value == 3) newData.drive = driveType.AWD;
        newData.lockDifferential = false;
        if(lockDifferential.value == 1) newData.lockDifferential = true;
        newData.brakeTarget_g = Round(brakeTarget.text, dig, 0.1f, 5f);
        newData.brakeBias_f = Round(brakeBias[0].text, dig, 0, 1, 0.01f);
        
        //Aero & SFX
        newData.cd = Round(Cd.text, dig, 0, 5);
        newData.ratio_LD = Round(ratio_LD.text, 3, -15, 15);
        newData.frontalAreaOverride = Round(frontalAreaOverride.text, dig, 0, 100000);
        newData.aeroBalance_f = Round(aeroBalance[0].text, dig, 0, 1, 0.01f);
        newData.aero_sensitivity[0] = Round(aero_sensitivity[0].text, dig, 0.1f, 1000);
        newData.aero_sensitivity[1] = Round(aero_sensitivity[1].text, dig, 0.1f, 1000);
        newData.shellName = (renderShell.value > 0) ? car.shells[renderShell.value-1].shellName : "";
        if(!newData.is_EV){
            newData.engineGain = data.engineGain;
            if(newData.engineGain == null || newData.engineGain.Length == 0) newData.engineGain = new Vector4[5];
        }
        int layer = Mathf.Clamp(engSoundLayer.value, 0, engSoundLayer.options.Count-2);
        float.TryParse(engVol[0].text, NumberStyles.Float, CultureInfo.InvariantCulture, out float volX);
        float.TryParse(engVol[1].text, NumberStyles.Float, CultureInfo.InvariantCulture, out float volY);
        float.TryParse(engPitch[0].text, NumberStyles.Float, CultureInfo.InvariantCulture, out float pitchZ);
        float.TryParse(engPitch[1].text, NumberStyles.Float, CultureInfo.InvariantCulture, out float pitchW);
        if(!newData.is_EV && engSoundLayer.value < engSoundLayer.options.Count-1) newData.engineGain[layer] = new Vector4(volX, volY, pitchZ, pitchW);
        float.TryParse(gearVol[0].text, NumberStyles.Float, CultureInfo.InvariantCulture, out float gearVolX);
        float.TryParse(gearVol[1].text, NumberStyles.Float, CultureInfo.InvariantCulture, out float gearVolY);
        float.TryParse(gearPitch[0].text, NumberStyles.Float, CultureInfo.InvariantCulture, out float gearPitchZ);
        float.TryParse(gearPitch[1].text, NumberStyles.Float, CultureInfo.InvariantCulture, out float gearPitchW);
        newData.gearGain = new Vector4(gearVolX, gearVolY, gearPitchZ, gearPitchW);
        return newData;
    }

    string Round(string input, int dig, float lowerBound = float.NaN, float upperBound = float.NaN, float modifier = 1)
    {
        // Convert commas to dots to support both decimal formats smoothly
        if (!string.IsNullOrEmpty(input))
        {
            input = input.Replace(',', '.');
        }

        // Safely parse input; default to 0f if empty or invalid
        if (!float.TryParse(input, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsedValue))
        {
            parsedValue = 0f;
        }

        float a = parsedValue * modifier;

        if (!float.IsNaN(lowerBound) && !float.IsNaN(upperBound))
        {
            a = Mathf.Clamp(a, lowerBound, upperBound);
        }

        return a.ToString("F" + dig, CultureInfo.InvariantCulture);
    }

    public void EditorChange()
    {
        revertData[2] = revertData[1];
        revertData[1] = revertData[0];
        revertData[0] = data;
        CarData temp = FromEditor();
        ToEditor(temp);
        if (temp != null)
        {
            data = temp;
            UpdateVehicle(data);
        }
        ChangeDescription("");
    }

    public void ClickSave()
    {
        saveText.text = "You are about to save this vehicle in a file with name ''<b>" + data.carName + ".json</b>''. \n";
        saveText.text += "Any existing save with the same name will be overwritten.";
        
        blockPanel.SetActive(true);
        saveMenu.SetActive(true);
    }

    public void ConfirmSave()
    {
        data.loaderIgnore = false;
        FileHandler.SaveCar(data);
        
        blockPanel.SetActive(false);
        saveMenu.SetActive(false);
    }

    public void ClickLoad()
    {
        blockPanel.SetActive(true);
        loadMenu.SetActive(true);

        List<CarData> cars = FileHandler.LoadAllCars();
        List<string> carNames = new List<string>();
        foreach(CarData car in cars)
        {
            if(!car.loaderIgnore) carNames.Add(car.carName);
        }
        selectLoad.ClearOptions();
        selectLoad.AddOptions(carNames);
    }

    public void ConfirmLoad()
    {
        waitTime = 0.5f;
        data = FileHandler.LoadCar(selectLoad.captionText.text);
        revertData[0] = data;
        ToEditor(data);
        UpdateVehicle(data);
        
        blockPanel.SetActive(false);
        loadMenu.SetActive(false);
        ChangeDescription("shellName");
    }

    public void Cancel()
    {
        blockPanel.SetActive(false);
        saveMenu.SetActive(false);
        loadMenu.SetActive(false);
    }

    public void TestDrive()
    {
        loadCarOnStart = "temp_car";
        SceneManager.LoadScene("TestArea");
    }

    public void UpdateGear()
    {
        if(gearNow+1>=data.gearRatio.Length) return;
        gearNow = gears.value;
        gearRatio.text = data.gearRatio[gearNow+1];
    }

    public void PlusGear()
    {
        string[] tempGear = data.gearRatio;
        data.gearRatio = new string[tempGear.Length+1];
        for(int i=0; i<data.gearRatio.Length; i++)
        {
            data.gearRatio[i] = (i<tempGear.Length) ? tempGear[i] : "0.1";
        }
        EditorChange();
    }

    public void MinusGear()
    {
        if(data.gearRatio.Length < 3) return;

        string[] tempGear = data.gearRatio;
        data.gearRatio = new string[tempGear.Length-1];
        for(int i=0; i<data.gearRatio.Length; i++)
        {
            data.gearRatio[i] = tempGear[i];
        }
        EditorChange();
    }

    public void UpdateEngSound(bool valChange = false)
    {
        if(valChange && waitTime > 0) return;
        
        int index = engSoundLayer.value;
        string vol0 = "--";
        string vol1 = "--";
        string pitch0 = "--";
        string pitch1 = "--";

        if(index < engSoundLayer.options.Count-1 && index < data.engineGain.Length)
        {
            if(data.engineGain[index] == null) data.engineGain[index] = new Vector4();
            vol0 = data.engineGain[index].x.ToString("F3");
            vol1 = data.engineGain[index].y.ToString("F3");
            pitch0 = data.engineGain[index].z.ToString("F3");
            pitch1 = data.engineGain[index].w.ToString("F3");
            engVol[0].readOnly = false;
            engVol[1].readOnly = false;
            engPitch[0].readOnly = false;
            engPitch[1].readOnly = false;
        }
        else
        {
            engVol[0].readOnly = true;
            engVol[1].readOnly = true;
            engPitch[0].readOnly = true;
            engPitch[1].readOnly = true;
        }

        engVol[0].text = vol0;
        engVol[1].text = vol1;
        engPitch[0].text = pitch0;
        engPitch[1].text = pitch1;
    }

    public void PlayEngine()
    {
        playEngine = true;
        engFactor = 0;
    }

    public void PlayGears()
    {
        playGears = true;
        gearFactor = 0;
    }

    public void ChangeDescription(string field)
    {
        string c = "";
        int size = 8;

        if (field == "")
        {
            c = "";
        }
        else if (field == "wheelbase")
        {
            c = "The distance between front and rear wheels. A longer wheelbase makes high-speed driving more stable, while a shorter one turns tighter and faster.";
        }
        else if (field == "trackwidth")
        {
            c = "The width between the left and right wheels. A wider track reduces side-to-side weight shift, providing higher cornering stability and grip.";
        }
        else if (field == "height")
        {
            c = "The height of the vehicle body. This sets the frontal profile for air resistance and can influence the height of the car's center of mass.";
        }
        else if (field == "sprungMass")
        {
            c = "The weight supported by the suspension. Heavier sprung mass causes more body lean and longer braking distances, requiring stiffer springs to control.";
        }
        else if (field == "COG")
        {
            c = "The 3D Center of Gravity offset from mid-wheelbase, mid-trackwidth, and the ground. Lower vertical COG cuts down on body roll and pitch, while shifting it front or rear changes handling balance.";
        }
        else if (field == "maxSteerAngle")
        {
            c = "The maximum angle the front wheels can turn. Higher values allow tighter turning radii at low speeds, but less precision at high speed.";
        }
        else if (field == "steerMaxNerf")
        {
            c = "Limits the max steering angle at higher speeds, allowing for improved input precision. This prevents front tires from scrubbing too hard and stops sudden high-speed spinouts.";
        }
        else if (field == "tireDiam")
        {
            c = "The diameter of the tires. Bigger tires change overall gearing, cushion bumps better, and slightly increase top speed.";
        }
        else if (field == "tire_k")
        {
            c = "The vertical stiffness of the tire rubber. Stiffer tires give sharp steering response, while softer tires absorb track bumps better.";
        }
        else if (field == "tire_damp")
        {
            c = "How quickly the tire rubber stops bouncing. Damping prevents the wheels from oscillating and hopping over quick bumps.";
        }
        else if (field == "rolling_resistance")
        {
            c = "The continuous drag force from tire rubber flexing on the track surface. Higher values reduce coasting distance and top speed.";
        }
        else if (field == "track_tire")
        {
            c = "How sticky the tire rubber is. Consumer cars sit between 0.0 and 0.1, while race tires have higher values, boosting overall cornering and braking grip.";
        }
        else if (field == "base_tire_groove")
        {
            c = "Tread depth ratio. It determines how well tires channel water in wet conditions versus how much dry rubber touches the track. Increasing this boosts wet, gravel, or snow grip, but decreases dry grip";
        }
        else if (field == "clearance")
        {
            c = "The distance between the car floor and the track surface. Lower clearance can lower the center of gravity but risks scraping over curbs.";
        }
        else if (field == "frame")
        {
            c = "Sprung frames are the basis of car suspension. Meanwhile, karts have their wheels bolted directly to the body: an unsprung frame.";
        }
        else if (field == "ackermann_percent")
        {
            c = "Angles the inner front wheel more than the outer wheel during turns. Higher values improve low-speed turning efficiency. Formula cars use negative Ackermann to employ scrubbing for grip.";
        }
        else if (field == "wheelMass")
        {
            c = "The weight of a single wheel assembly. Lighter wheels react faster to bumps and accelerate quicker due to lower rotational inertia.";
        }
        else if (field == "fq")
        {
            c = "Front and rear suspension bounce stiffness in Hertz. Higher values suit flat race tracks, while lower values offer better bump absorption.";
        }
        else if (field == "rollGradient")
        {
            c = "How many degrees the body leans per G-force of cornering. Lower numbers mean stiffer anti-roll setups and faster turn-in response.";
        }
        else if (field == "extra_ARB")
        {
            c = "Front and rear anti-roll bar stiffness offset. A front bar that is stiffer than the rear generates understeer; the opposite is true for oversteer.";
        }
        else if (field == "antiDive")
        {
            c = "Front suspension geometry that resists nose-dipping under hard braking. Keeps the car level for better braking stability.";
        }
        else if (field == "antiLift")
        {
            c = "Rear suspension geometry that prevents the back end from lifting up during heavy braking or squating under hard acceleration.";
        }
        else if (field == "ratioDamp_c")
        {
            c = "Shock absorber compression stiffness. Controls how fast the suspension compresses when hitting bumps or loading weight into corners.";
        }
        else if (field == "ratioDamp_r")
        {
            c = "Shock absorber rebound stiffness. Controls how quickly springs push back out after compressing, preventing the body from bouncing.";
        }
        else if (field == "peakPower")
        {
            c = "Total electric motor power. Dictates motor acceleration and top-end pull.";
            if(!data.is_EV) c = "Peak engine horsepower. Higher numbers give faster overall acceleration and higher top speeds when kept in the powerband.";
        }
        else if (field == "high_rpm")
        {
            c = "The maximum RPM that the motor can reach. The final drive must be adjusted to make sure the car reaches the desired top speed.";
            if(!data.is_EV) c = "The engine RPM limit. Driving past this triggers rev limiters and forces gear shifts to protect the engine.";
        }
        else if (field == "idle_rpm")
        {
            c = "Engine speed when sitting at a stop with no gas applied. Keeps the motor running and provides initial launch torque.";
        }
        else if (field == "engine_inertia")
        {
            c = "How heavy the engine flywheel feels. Lower inertia lets engine RPM rev up and down fast, making shifts snappier.";
        }
        else if (field == "engine_friction")
        {
            c = "Internal drag inside the engine. Higher values slow down revs faster off-throttle and increase engine braking effect.";
        }
        else if (field == "finalDrive")
        {
            c = "The main gear ratio scaling the entire gearbox. Higher numbers give punchier acceleration, while lower numbers increase top speed.";
        }
        else if (field == "reverseRatio")
        {
            c = "The gear ratio used for reverse. Determines backing-up speed and reverse throttle sensitivity.";
        }
        else if (field == "gearRatio")
        {
            c = "List of forward gear ratios. Lower numerical ratios favour high top speeds; higher ratios deliver faster acceleration.";
        }
        else if (field == "drive")
        {
            c = "The traction type strongly influences power delivery, traction, cornering balance, and the required driving style.";
        }
        else if (field == "lockDifferential")
        {
            c = "Locks left and right wheels together, helping the rear wheels break traction for drifting.";
        }
        else if (field == "brakeTarget")
        {
            c = "Max braking power in G-forces. Controls maximum stopping power delivered by the breaks. This must be adjusted to ensure that the tires don't lock up instantly.";
        }
        else if (field == "brakeBias")
        {
            c = "Braking balance percentage sent to the front. More front bias adds stability; more rear bias lets the car rotate into turns.";
        }
        else if (field == "cd")
        {
            c = "Aerodynamic drag coefficient. Higher drag slows the car down significantly at high speeds and reduces overall top speed.";
        }
        else if (field == "ratio_LD")
        {
            c = "Lift to drag ratio. More negative values give stronger cornering grip at speed without adding too much top-speed drag. A positive value indicates that the car produce lift at speed, making it unstable.";
        }
        else if (field == "frontalAreaOverride")
        {
            c = "Overrides default vehicle size measurements for air resistance math. Directly increases or decreases overall drag forces. Leave ''0'' for default calculations.";
        }
        else if (field == "aeroBalance_f")
        {
            c = "Percentage of downforce pushing on front wheels. Higher front balance reduces high-speed understeer but can make the rear loose.";
        }
        else if (field == "aero_sensitivity")
        {
            c = "Changes aero forces based on pitch and ride height. Simulates ground-effect downforce loss when the car leans or rides too high.";
        }
        else if (field == "vol_base")
        {
            c = "The baseline of the audio volume for this sound.";
        }
        else if (field == "vol_gain")
        {
            c = "The increase in volume of this sound with increasing speed.";
        }
        else if (field == "pitch_base")
        {
            c = "The baseline of the audio pitch for this sound.";
        }
        else if (field == "pitch_gain")
        {
            c = "The increase in pitch of this sound with increasing speed.";
        }
        else if(field == "shellName")
        {
            c = "The name of the body model linked to this car, having no influence on handling. \n";
            size = 7;
            if (data.shellName == "")
            {
                c += car.GetFirstNLines(car.base_wheels_license, 8);
            }
            else
            {
                int index = car.FindShellByName(data.shellName);
                c += car.GetFirstNLines(car.shells[index].license, car.shells[index].license_lines);
            }
        }

        description.text = c;
        description.fontSize = size;
    }

    void MenuMusic()
    {
        songCnt = BoundSongCnt(songCnt);
        if(musicPlayer.isPlaying == false && (musicPlayer.time >= songs[BoundSongCnt(songCnt-1)].time || musicPlayer.time == 0))
        {
            musicPlayer.clip = songs[songCnt].audio;
            musicPlayer.Play();
            songCnt = BoundSongCnt(songCnt+1);
        }

        int index = (songCnt==0) ? songs.Length-1 : songCnt-1;
        songText[0].text = songText[1].text = "'" + songs[index].title + "' by " + songs[index].author;
        musicPlayer.volume = songs[index].volume * car.sfx_volume / 9f;

        float x = (20 - (songs[index].title.Length + songs[index].author.Length)) * 3.9f;
        float target = note_y.x + note_y.y*1.2f;
        float y = Mathf.Lerp(note.anchoredPosition.y, target, note_lerp);
        note.anchoredPosition = new Vector2(x, y);

        if(note_y.z > 0) note_y.z -= Time.deltaTime;
        else
        {
            note_y.y *= -1;
            note_y.z = note_time;
        }

        if (musicPlayer.isPlaying)
        {
            pauseText.text = "||";
        }
        else
        {
            pauseText.text = "►";
        }
    }

    int BoundSongCnt(int cnt)
    {
        if(cnt>=songs.Length) cnt-=songs.Length;
        if(cnt < 0) cnt = songs.Length + cnt;
        return cnt;
    }

    public void NextSong()
    {
        musicPlayer.Stop();
    }

    public void PrevSong()
    {
        musicPlayer.Stop();
        songCnt-=2;
    }
    
    public void PauseSong()
    {
        if(musicPlayer.isPlaying) musicPlayer.Pause();
        else musicPlayer.UnPause();
    }

    Music[] ShuffleMusic(Music[] input)
    {
        Music[] result = new Music[input.Length];
        int i=0;
        while (i < input.Length)
        {
            int pick = Random.Range(0, input.Length);
            if (input[pick] != null)
            {
                result[i] = input[pick];
                input[pick] = null;
                i++;
            }
        }
        
        return result;
    }

    public void Quit()
    {
        Application.Quit();
    }
}
