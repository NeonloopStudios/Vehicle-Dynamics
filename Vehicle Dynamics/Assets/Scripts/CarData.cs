using System;
using UnityEngine;

public enum driveType
{
    FWD, //forward wheel drive
    RWD, //rear wheel drive
    EWD, //4 wheel drive (Equal split between axles)
    AWD //all wheel drive
}

[Serializable]
public class CarData
{
    public string carName;
    public bool loaderIgnore;

    //Chassis & Mass
    public string wheelbase; //in m
    public string trackwidth; //in m
    public string height; //in m
    public string sprungMass; //in kg
    public string[] COG = new string[3]; //x is 0; y is 1; z is 2
    public string maxSteerAngle; //deg
    public string steerSpeed; //deg per second, for keyboard input
    public string steerSpeedNerf; //removed deg per second as car speed increases, up to a limit
    public string steerMaxNerf; //removed deg of max steer angle as car speed increases, up to a limit
    public string shellName;

    //Tire
    public string tireDiam;
    public string tire_k; //the radial stiffness of the tire in N/m
    public string tire_damp; //the damping coefficient of the tire in N/(m/s)
    public string rolling_resistance;
    public string track_tire;
    public string base_tire_groove;

    //Suspension
    public string clearance; //at static loaded conditions, in m
    public string ackermann_percent;
    public bool unsprungFrame; //if true the vehicle's wheels are connected directly to the frame
    public string wheelMass; //tire and upright assembly
    public string[] fq = new string[2]; //first front axle then rear axle; target ride frequencies
    public string rollGradient; //degrees of body roll per lateral G
    public string[] extra_ARB = new string[2];
    public string antiDive;
    public string antiLift;
    public string ratioDamp_c; //compression
    public string ratioDamp_r; //rebound

    //Engine & Braking
    public bool is_EV;
    public string kw_power; //for EV
    public string rated_rpm; //the rated rpm of the electric motor; leave blank for ICE
    public string horsepower; //for ICE; in hp, convert to kW for VehicleDynamics.cs
    public string redline_rpm; //for ICE in rpm; leave blank for EV
    public string idle_rpm;
    public string engine_inertia; //in SI units
    public string engine_friction; //as a fraction of the torque at max shaftpower and redline rpm; only for ICE
    public string finalDrive; //for each turn of the wheels how many times does the gearbox shaft turn
    public string reverseRatio;
    public string[] gearRatio; //value with index zero doesn't matter as it correlates with neutral; for each turn of the gearbox shaft how many times does the engine turn
    public driveType drive;
    public bool lockDifferential;
    public string brakeTarget_g; //maximum braking g-force
    public string brakeBias_f; //fraction

    //Aerodynamics
    public string cd;
    public string ratio_LD; //negative for downforce
    public string frontalAreaOverride; //override the normal calculations, in m^2
    public string aeroBalance_f; //front, fraction
    public string[] aero_sensitivity = new string[2];

    //Effects
    public Vector4[] engineGain;
    public Vector4 gearGain;
}
