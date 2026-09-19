using UnityEngine;
using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;

public static class FileHandler
{
    private static string SaveFolder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "CarSaves"));

    public static void CreateDirectory() //if it doesn't exist already
    {
        Directory.CreateDirectory(SaveFolder);
    }

    public static void SaveCar(CarData car, string name = null)
    {
        CreateDirectory();

        string json = JsonUtility.ToJson(car, true);
        string trueName = (name==null) ? car.carName : name;
        string path = Path.Combine(SaveFolder, trueName + ".json");

        File.WriteAllText(path, json);
    }

    public static CarData LoadCar(string carName)
    {
        string filename = carName + ".json";
        string path = Path.Combine(SaveFolder, filename);

        if (!File.Exists(path))
        {
            return null;
        }

        string json = File.ReadAllText(path);

        return JsonUtility.FromJson<CarData>(json);
    }

    public static List<CarData> LoadAllCars(bool ignore = false)
    {
        List<CarData> cars = new List<CarData>();
        CreateDirectory();

        string[] files = Directory.GetFiles(SaveFolder, "*.json");

        foreach(string file in files)
        {
            string json = File.ReadAllText(file);
            CarData car = JsonUtility.FromJson<CarData>(json);
            if(!(ignore && car.loaderIgnore)) cars.Add(car);
        }

        return cars;
    }
}
