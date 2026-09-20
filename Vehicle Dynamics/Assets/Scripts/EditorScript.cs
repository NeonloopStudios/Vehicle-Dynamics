using System.IO;
using UnityEngine;
using UnityEngine.PlayerLoop;
using UnityEngine.UI;
using TMPro;
using System.Globalization;
using System.Collections.Generic;
using UnityEngine.SceneManagement;
using System.Runtime.Serialization.Formatters;
using UnityEditor;

public class EditorScript : MonoBehaviour
{
    [Header("Variables")]

    [Header("Refferences")]
    public VehicleDynamics car;
    public Transform camAnchor;
    public Slider zoomSlide;
    public Slider turnSlide;
    public GameObject[] tabButtons;
    public GameObject[] tabObjs;
    public GameObject blockPanel;
    public GameObject saveMenu;
    public TMP_Text saveText;
    public GameObject loadMenu;
    public TMP_Dropdown selectLoad;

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

    [Header("Troque")]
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
    public TMP_InputField[] gearVol = new TMP_InputField[2];
    public TMP_InputField[] gearPitch = new TMP_InputField[2];
    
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
    bool ignoreEng;
    bool doubleLoad;
    
    void Start()
    {
        //Cam and UI
        camObj = camAnchor.GetChild(0);
        defaultCamPos = camObj.localPosition;
        defaultCamFOV = camObj.GetComponent<Camera>().fieldOfView;
        zoomSlide.value = 1;
        turnSlide.value = 0;
        TabButton(0);
        blockPanel.SetActive(false);
        saveMenu.SetActive(false);
        loadMenu.SetActive(false);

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
        UpdateVehicle(data);
    }

    void Update()
    {
        ScaleCamera(data);
        HandleUI();
    }

    void UpdateVehicle(CarData data)
    {
        car.FromCarData("", data);
    }

    void ScaleCamera(CarData data)
    {
        //Radius
        float now_scale = Mathf.Sqrt(Mathf.Pow(float.Parse(data.wheelbase)/2, 2) + Mathf.Pow(float.Parse(data.trackwidth)/2, 2));
        float scaling = now_scale / 1.5838f;

        //Height
        float height_scale = float.Parse(data.height) / 1.19f;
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
        wheelMass.text = newData.wheelMass;
        rollGradient.text = newData.rollGradient;
        for(int i=0; i<2; i++)
        {
            fq[i].text = newData.fq[i];
            string add1 = "";
            float ext_arb;
            float.TryParse(newData.extra_ARB[i], out ext_arb);
            if(newData.extra_ARB[i] != null && newData.extra_ARB[i] != "") add1 = (ext_arb > 0) ? "+" : "";
            extra_ARB[i].text = add1 + Round(newData.extra_ARB[i], 1, modifier: 100);

            string add2 = (i<1) ? "F:   " : "R:   ";
            wheelRate[i].text = add2 + (car.wheelRate[i] / 1000).ToString("F2");
            ARB_k[i].text = add2 + (car.ARB_k[i] / ((1 + car.extra_ARB[i]) * 1000)).ToString("F2");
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
            float.TryParse(newData.kw_power, out pow);
            eq = (pow / car.ToKw).ToString("F1") + " hp";
        }
        else if(!newData.is_EV && newData.horsepower!=null && newData.horsepower != "")
        {
            float.TryParse(newData.horsepower, out pow);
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
        float.TryParse(newData.brakeBias_f, out bb);
        if(newData.brakeBias_f!=null && newData.brakeBias_f!="") brakeBias[1].text = Round((1 - bb).ToString("F2"), 1, modifier: 100);
        
        //Aero & SFX
        Cd.text = newData.cd;
        ratio_LD.text = newData.ratio_LD;
        frontalAreaOverride.text = newData.frontalAreaOverride;
        aeroBalance[0].text = Round(newData.aeroBalance_f, 1, modifier: 100);
        float ab;
        float.TryParse(newData.aeroBalance_f, out ab);
        if(newData.aeroBalance_f!=null && newData.aeroBalance_f!="") aeroBalance[1].text = Round((1 - ab).ToString("F2"), 1, modifier: 100);
        aero_sensitivity[0].text = newData.aero_sensitivity[0];
        aero_sensitivity[1].text = newData.aero_sensitivity[1];
        int indx = -1;
        int j = 0;
        while(j<car.shells.Length && indx<0)
        {
            if (car.shells[j].shellName == newData.shellName)
            {
                indx = j+1;
            }
            j++;
        }
        renderShell.value = (indx >= 0) ? indx : 0;
        UpdateEngSound();
        gearVol[0].text = newData.gearGain.x.ToString("F3");
        gearVol[1].text = newData.gearGain.y.ToString("F3");
        gearPitch[0].text = newData.gearGain.z.ToString("F3");
        gearPitch[1].text = newData.gearGain.w.ToString("F3");

        if (doubleLoad)
        {
            doubleLoad = false;
            data = FileHandler.LoadCar(selectLoad.captionText.text);
            revertData[0] = data;
            UpdateVehicle(data);
            ignoreEng = true;
            EditorChange();
        }
    }

    //Collect car data from editor
    CarData FromEditor()
    {
        CarData newData = new CarData();
        int dig = 2;
        newData.carName = carName.text;
        newData.steerSpeed = data.steerSpeed;
        newData.steerSpeedNerf = data.steerSpeedNerf;

        //Chassis & Mass
        newData.wheelbase = Round(wheelbase.text, dig, 0.1f, 10f);
        float past_clear;
        float.TryParse(revertData[0].clearance, out past_clear);
        newData.trackwidth = Round(trackwidth.text, dig, 0.1f, 10f + past_clear);
        newData.height = Round(height.text, dig, 0.1f, 10f);
        newData.sprungMass = Round(sprungMass.text, 2);
        float tw, h, wb;
        float.TryParse(newData.trackwidth, out tw);
        float.TryParse(newData.height, out h);
        float.TryParse(newData.wheelbase, out wb);
        newData.COG[0] = Round(COGx.text, dig, -tw/2, tw/2);
        newData.COG[1] = Round(COGy.text, dig, 0f, h);
        newData.COG[2] = Round(COGz.text, dig, -wb/2, wb/2);
        newData.maxSteerAngle = Round(maxSteerAngle.text, dig);
        newData.steerMaxNerf = Round(steerMaxNerf.text, dig);
        newData.ackermann_percent = Round(ackermann_percent.text, 1, -2f, 2f, 0.01f);

        //Tire & Suspension
        newData.tireDiam = Round(tireDiam.text, dig, 0.1f, 2f);
        newData.tire_k = Round(tire_k.text, dig, 50000f, 500000f, 1000f);
        newData.tire_damp = Round(tire_damp.text, dig, 25f, 200f);
        newData.rolling_resistance = Round(rolling_resistance.text, 3, 0f, 0.1f);
        newData.track_tire = Round(track_tire.text, dig, 0, 1);
        newData.base_tire_groove = Round(base_tire_groove.text, dig, 0, 0.5f);
        newData.clearance = Round(clearance.text, dig, 0.07f, 3f);
        if(newData!=null && newData.clearance!="" && revertData[0]!=null && revertData[0].clearance != "")
        {
            float clear;
            float.TryParse(newData.clearance, out clear);
            float add = clear - past_clear;
            newData.height = (h + add).ToString("F2");
        }
        float mass;
        float.TryParse(newData.sprungMass, out mass);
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
            newData.gearRatio[gearNow+1] = Round(gearRatio.text, dig, 0.01f, 100f);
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
        newData.engineGain = data.engineGain;
        int layer = Mathf.Clamp(engSoundLayer.value, 0, 3);
        float.TryParse(engVol[0].text, out float volX);
        float.TryParse(engVol[1].text, out float volY);
        float.TryParse(engPitch[0].text, out float pitchZ);
        float.TryParse(engPitch[1].text, out float pitchW);
        if(!ignoreEng) newData.engineGain[layer] = new Vector4(volX, volY, pitchZ, pitchW);
        float.TryParse(gearVol[0].text, out float gearVolX);
        float.TryParse(gearVol[1].text, out float gearVolY);
        float.TryParse(gearPitch[0].text, out float gearPitchZ);
        float.TryParse(gearPitch[1].text, out float gearPitchW);
        newData.gearGain = new Vector4(gearVolX, gearVolY, gearPitchZ, gearPitchW);
        
        ignoreEng = false;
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
        data = FromEditor();
        if(data != null) UpdateVehicle(data);
        Debug.Log(data.carName);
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
        doubleLoad = true;
        data = FileHandler.LoadCar(selectLoad.captionText.text);
        revertData[0] = data;
        UpdateVehicle(data);
        ignoreEng = true;
        EditorChange();
        
        blockPanel.SetActive(false);
        loadMenu.SetActive(false);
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

    public void UpdateEngSound()
    {
        int index = engSoundLayer.value;
        string vol0 = "--";
        string vol1 = "--";
        string pitch0 = "--";
        string pitch1 = "--";

        if(index <= 3 && index < data.engineGain.Length)
        {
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
}
