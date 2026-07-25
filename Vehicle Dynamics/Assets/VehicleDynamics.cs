using Unity.VisualScripting;
using UnityEngine;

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
    //Coordinates (and their 0 point): Z is forward (mid wheelbase), X is right (centerline), Y is up (lower wishbone)

    [Header("Universal")]
    public float g; //gravitational acceleration

    [Header("Chassis & Mass")]
    public float wheelbase; //in m
    public float trackwidth; //in m
    public float sprungMass; //in kg
    public Vector3 COG;

    [Header("Tire")]
    public float tireDiam;
    public Surface[] surfaces;
    public float C_coeff; //multiplied with the C for the lateral force to get the longitudinal force
    
    [Header("Suspension")]
    public float WishboneHeight; //height between wishbones
    public float[] fq; //first front axle then rear axle; target ride frequencies
    
    [Header("References")]
    public Rigidbody rb;
    public BoxCollider col;
    public Transform cogShow;
    public Transform faShow;
    public Transform raShow;

    //PRIVATE
    public Vector3 FA; //front axle
    public Vector3 RA; //rear axle
    float weightFrac; //fraction of weight on front axle, static loaded
    float[] weightDis = new float[2]; //the static loaded weight per tire; first front axle then rear axle
    float[] wheelRate = new float[2];
    float[] restPos = new float[2]; //the unloaded vertical position of the tire centers wrt (0,0,0)
    //Tires: 0 is front left, 1 is front right, 2 is rear left, 3 is rear right
    float[] tirePos = new float[4]; //current tire vertical positions
    float[] tireVel = new float[4]; //current tire vertical velocities

    void Start()
    {
        VehicleSetUp();
        tirePos[0] = restPos[0];
        tirePos[1] = restPos[0];
        tirePos[2] = restPos[1];
        tirePos[3] = restPos[1];
    }

    void Update()
    {
        Physics.gravity = new Vector3(0f, -g, 0f); 
        VehicleSetUp();
    }

    void VehicleSetUp()
    {
        //Set mass
        rb.mass = sprungMass;
        rb.centerOfMass = COG;
        cogShow.localPosition = rb.centerOfMass;

        //Set axles and weight distribution
        FA = new Vector3(0f, 0f, wheelbase/2);
        RA = new Vector3(0f, 0f, -wheelbase/2);
        faShow.localPosition = FA;
        raShow.localPosition = RA;
        weightFrac = (wheelbase/2 + COG.z) / wheelbase;
        weightDis[0] = weightFrac * sprungMass * 0.5f;
        weightDis[1] = (1-weightFrac) * sprungMass * 0.5f;

        //Set collider
        col.center = new Vector3(0, COG.y, 0);
        col.size = new Vector3(trackwidth, 2 * COG.y, 1.1f * wheelbase);

        //Set wheel rates
        wheelRate[0] = weightDis[0] * Mathf.Pow(2 * Mathf.PI * fq[0], 2);
        wheelRate[1] = weightDis[1] * Mathf.Pow(2 * Mathf.PI * fq[1], 2);

        //Set tire unloaded positions
        restPos[0] = -(weightDis[0] * g) / wheelRate[0];
        restPos[1] = -(weightDis[1] * g) / wheelRate[1];
    }
}
