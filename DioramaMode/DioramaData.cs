using System;
using System.Collections.Generic;
using UnityEngine;

namespace DioramaMode
{
    [Serializable]
    public class DioramaSceneData
    {
        public string sceneName;
        public string saveTime;
        public List<FurnitureSaveData> furnitures = new List<FurnitureSaveData>();
        public List<CharacterSaveData> characters = new List<CharacterSaveData>();
    }

    [Serializable]
    public class FurnitureSaveData
    {
        public string assetName;
        public float posX, posY, posZ;
        public float rotX, rotY, rotZ, rotW;
    }

    [Serializable]
    public class BoneSaveData
    {
        public string boneName;
        // Используем локальные координаты, чтобы поза не ломалась при перемещении тела
        public float localPosX, localPosY, localPosZ;
        public float localRotX, localRotY, localRotZ, localRotW;
    }

    [Serializable]
    public class CharacterSaveData
    {
        public string characterName;
        public float posX, posY, posZ;
        public float rotX, rotY, rotZ, rotW;
        public List<BoneSaveData> bones = new List<BoneSaveData>();
    }
}
