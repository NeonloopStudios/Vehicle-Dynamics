using Unity.VisualScripting;
using UnityEditor.IMGUI.Controls;
using UnityEngine;
using UnityEngine.SocialPlatforms;

[System.Serializable]
public class Surface
{
    public string name;
    public float B; //stiffness
    public float C; //shape; value is for the lateral force, for the longitudinal force it is multiplied by a coeff
    public float D;
    public float E;
}

public class VehicleDynamics : MonoBehaviour
{
    //Coordinates (and their 0 point): Z is forward (mid wheelbase), X is right (centerline), Y is up (road surface, when static loaded)

    [Header("Universal")]
    public float g; //gravitational acceleration

    [Header("Chassis & Mass")]
    public float wheelbase; //in m
    public float trackwidth; //in m
    public float sprungMass; //in kg
    public Vector3 COG;
    public float maxSteerAngle; //deg
    public float steerSpeed; //deg per second

    [Header("Tire")]
    public float tireDiam;
    public float tire_k; //the radial stiffness of the tire in N/m
    public float tire_damp; //the damping coefficient of the tire in N/(m/s)
    public float rolling_resistance;
    public Surface[] surfaces;
    public float C_coeff; //multiplied with the C for the lateral force to get the longitudinal force
    public int surfaceNr;
    public float nrOfTireRays;
    
    [Header("Suspension")]
    public float clearance; //at static loaded conditions, in m
    public float wheelMass; //tire and upright assembly
    public float[] fq; //first front axle then rear axle; target ride frequencies
    public float rollGradient; //degrees of body roll per lateral G
    [Range(0,1)] public float antiDive;
    [Range(0,1)] public float antiLift;
    [Range(0,1)] public float ratioDamp_c; //compression
    [Range(0,1)] public float ratioDamp_r; //rebound

    [Header("Engine & Braking")]

    
    [Header("References")]
    public Rigidbody rb;
    public BoxCollider col;
    public GameObject cogShow;
    public GameObject faShow;
    public GameObject raShow;
    public GameObject floor;
    public Vector2 slip; //first angle in deg, then ratio

    //PRIVATE
    public Vector3 FA; //front axle
    public Vector3 RA; //rear axle
    float weightFrac; //fraction of weight on front axle, static loaded
    float[] weightDis = new float[2]; //the static loaded weight per tire; first front axle then rear axle
    float[] wheelRate = new float[2]; //in N/m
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
    float[] ARB_k = new float[2]; //front and rear ARB stiffness in N/m
    Vector3 localVel = Vector3.zero;
    Vector3 prevVel = Vector3.zero;
    Vector3 localAccel = Vector3.zero; //braking is negative in z
    float[] damp_c = new float[2]; //damping rate in compression, in N/(m/s)
    float[] damp_r = new float[2]; //damping rate in rebound, in N/(m/s)
    float[] slipAngle = new float[4]; //in rad
    float[] slipRatio = new float[4];
    float[] wheelSpeed = new float[4];
    public float steerAngle; //deg; positive is right
    float[] prev_vel_ang = new float[4]; //the previous angular velocity of each tire
    float throttle;
    float brake;
    float[] wheelAng = new float[4];

    void Start()
    {
        VehicleSetUp();
        tirePos[0] = restPos[0];
        tirePos[1] = restPos[0];
        tirePos[2] = restPos[1];
        tirePos[3] = restPos[1];
        for(int i=0; i<4; i++) tireForce[i] = 0;
        for(int i=0; i<4; i++) tireFwd[i] = transform.forward;
    }

    void Update()
    {
        Physics.gravity = new Vector3(0f, -g, 0f); 
        InputControls();
    }

    void OnValidate()
    {
        VehicleSetUp();
    }

    void FixedUpdate()
    {   
        //Find velocity, acceleration, and other values
        Instruments();
        
        //Solve the positions, velocities, and forces on each tire
        for(int i=0; i<4; i++)
        {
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
            tireForce[i] = res.z;

            rb.AddForceAtPosition(-tireForce[i] * transform.up, tireCtr);
            //Debug.Log(i + "   " + tirePos[i] + "   " + tireVel[i] + "   " + tireForce[i]);

            //Find the slip angle and slip ratio
            slipAngle[i] = SlipAngle(i, tireCtr, tireFwd[i]);
            slipRatio[i] = SlipRatio(i);

            //slipAngle[i] = slip.x * Mathf.Deg2Rad;
            //slipRatio[i] = slip.y;
        }

        Debug.Log(ctrVel[2].magnitude * ctrVel_sign[2] + "   " + wheelSpeed[2] + "   " + slipRatio[2] + "   " + WheelTorque(2) + "   " + (contactForce[2].z * tireDiam * 0.5f));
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
        col.center = new Vector3(0, COG.y, 0);
        col.size = new Vector3(trackwidth, 2 * (COG.y - clearance), 1.1f * wheelbase);

        //Set wheel rates
        wheelRate[0] = weightDis[0] * Mathf.Pow(2 * Mathf.PI * fq[0], 2);
        wheelRate[1] = weightDis[1] * Mathf.Pow(2 * Mathf.PI * fq[1], 2);

        //Set tire unloaded positions
        restPos[0] = tireDiam/2 - (weightDis[0] * g) / wheelRate[0];
        restPos[1] = tireDiam/2 - (weightDis[1] * g) / wheelRate[1];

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
        }

        //Find damping rate
        float[] crt_damp = new float[2]; //critical damping rate per wheel (the same for the wheels on an axle), in N/(m/s)
        for(int i=0; i<2; i++)
        {
            crt_damp[i] = 2 * Mathf.Sqrt(wheelRate[i] * weightDis[i]);
            damp_c[i] = crt_damp[i] * ratioDamp_c;
            damp_r[i] = crt_damp[i] * ratioDamp_r;
        }
    }

    void Instruments()
    {
        //Local velocity and acceleration
        localVel = transform.InverseTransformDirection(rb.linearVelocity);
        localAccel = (localVel - prevVel) / Time.fixedDeltaTime;
        prevVel = localVel;

        //Debug.Log(localVel + "   " + localAccel);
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
        float transferredWeight = (sprungMass * localAccel.z * COG.y) / wheelbase;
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
        pos = tirePos[i] + vel * dt + 0.5f * accel * Mathf.Pow(dt, 2);

        //if(i==1) Debug.Log("c " + contactForce[i].y + " |  s " + springForce + " |  a " + antiForce + " |  b " + barForce + " |  d " + damperForce);
        
        return new Vector3(pos, vel, springForce + antiForce + barForce + damperForce);
    }

    Vector3 ContactSolver(int i, out Vector3 origin) //between tire and ground
    {
        Vector3 force = Vector3.zero; //using the same coordinate system

        Vector3 localOrigin = (i<2) ? new Vector3(0, tirePos[i], FA.z) : new Vector3(0, tirePos[i], RA.z);
        localOrigin = (i%2==0) ? new Vector3(-trackwidth/2, localOrigin.y, localOrigin.z) : new Vector3(trackwidth/2, localOrigin.y, localOrigin.z);
        origin = transform.TransformPoint(localOrigin);

        DrawWheels(i, origin);

        for(int j=0; j<=nrOfTireRays; j++)
        {
            float angle = Mathf.PI * j / nrOfTireRays; //in rad
            Vector3 direction = -transform.up * Mathf.Sin(angle) + tireFwd[i] * Mathf.Cos(angle);

            RaycastHit hit;
            if (Physics.Raycast(origin, direction, out hit, tireDiam/2) && hit.transform != this.transform)
            {
                Debug.DrawRay(origin, direction * tireDiam/2, Color.red);
                Debug.DrawRay(origin, direction * hit.distance, Color.green);

                //Radial Force
                float dx = tireDiam/2 - hit.distance;
                float k = (nrOfTireRays > 3) ? tire_k / (nrOfTireRays/3) : tire_k;
                float f_temp = Mathf.Max(0f, k * dx - tireVel[i] * tire_damp);
                Vector2 f = new Vector2(f_temp, f_temp); //x is longitudinal component and y is vertical component

                float ang = 90 * Mathf.Deg2Rad - angle; //angle between ray and vertical; positive if in front of vertical ray, negative if behind
                
                f = new Vector2(f.x * Mathf.Sin(Mathf.Abs(ang)), f.y * Mathf.Cos(Mathf.Abs(ang)));
                if(ang > 0) f = new Vector2(-f.x, f.y);

                force += new Vector3(0f, f.y, f.x);

                //Grip Force
                Surface sf = surfaces[surfaceNr];
                float B_rad = sf.B * Mathf.Deg2Rad;

                float f_lat = Mathf.Abs(f.y) * sf.D * Mathf.Sin(sf.C * Mathf.Atan(B_rad * slipAngle[i] - sf.E * (B_rad * slipAngle[i] - Mathf.Atan(B_rad * slipAngle[i])))); //in X direction
                float f_long = Mathf.Abs(f.y) * sf.D * Mathf.Sin(sf.C * C_coeff * Mathf.Atan(B_rad * slipRatio[i] - sf.E * (B_rad * slipRatio[i] - Mathf.Atan(B_rad * slipRatio[i])))); //in Z direction
            
                force += new Vector3(f_lat, 0f, f_long);
            }
            else
            {
                Debug.DrawRay(origin, direction * tireDiam/2, Color.green);
            }
        }

        //Add tire lateral and longitudinal forces to vehicle
        rb.AddForceAtPosition(force.x * transform.right + force.z * transform.forward, origin - transform.up * tireDiam * 0.5f);
        
        return force;
    }

    Vector3 SteerSolver(int i)
    {
        Vector3 fwd = Vector3.zero;

        float angle = 90 - steerAngle; //convert to trigo circle
        angle = angle * Mathf.Deg2Rad;
        fwd = transform.forward * Mathf.Sin(angle) + transform.right * Mathf.Cos(angle);

        return fwd.normalized;
    }

    float WheelTorque(int i) //the driving/braking torque at the wheel hub, in Nm, positive so that the force at the contact point is acting back (to z-)
    {
        float torque = slip.y;

        return torque;
    }

    float WheelSpeed(int i)
    {
        float vel_ang = 0;
        float accel_ang = 0;

        float resistance = rolling_resistance * contactForce[i].y * ctrVel_sign[i];
        if (ctrVel[i].magnitude < 1) resistance = resistance * ctrVel[i].magnitude;

        float torque = WheelTorque(i) - (contactForce[i].z * tireDiam * 0.5f) - (resistance * tireDiam * 0.5f); //positive so that the force at the contact point is acting back (to z-)
        float inertia = 0.5f * wheelMass * Mathf.Pow(tireDiam/2, 2);

        accel_ang = torque / inertia;
        vel_ang = prev_vel_ang[i] + accel_ang * Time.fixedDeltaTime;
        prev_vel_ang[i] = vel_ang;

        if(ctrVel[i].magnitude < 0.1f) vel_ang = vel_ang * ctrVel[i].magnitude;

        return vel_ang;
    }

    float SlipAngle(int i, Vector3 tireCtr, Vector3 fwd)
    {
        float angle = 0;

        ctrVel[i] = (tireCtr - prevCtrPos[i]) / Time.fixedDeltaTime;
        angle = Vector3.SignedAngle(fwd, ctrVel[i], -transform.up);

        if(Mathf.Abs(angle) > 90) angle = -Vector3.SignedAngle(-fwd, ctrVel[i], -transform.up);

        prevCtrPos[i] = tireCtr;

        if (ctrVel[i].magnitude < 1)
        {
            angle = angle * ctrVel[i].magnitude;
        }

        //Debug.Log(i + "   " + angle);

        return angle;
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
        if(i==2) Debug.Log(Vector3.Angle(tireFwd[i], ctrVel[i]));

        float contactVel = wheelSpeed[i] * tireDiam * 0.5f;
        ratio = (contactVel - ctrVel[i].magnitude * ctrVel_sign[i]) / Mathf.Max(Mathf.Abs(contactVel), ctrVel[i].magnitude);

        if (ctrVel[i].magnitude < 1)
        {
            ratio = ratio * ctrVel[i].magnitude;
        }

        return ratio;
    }

    void DrawWheels(int i, Vector3 origin)
    {
        wheelAng[i] = wheelAng[i] + wheelSpeed[i] * Time.fixedDeltaTime;
        
        for(int j=0; j<=6; j++)
        {
            float angle = wheelAng[i] + 2 * Mathf.PI * j / 6; //in rad
            Vector3 direction = -transform.up * Mathf.Sin(angle) + tireFwd[i] * Mathf.Cos(angle);

            Debug.DrawRay(origin, direction * tireDiam/2, Color.white);
        }
    }

    void InputControls()
    {
        
    }
}
