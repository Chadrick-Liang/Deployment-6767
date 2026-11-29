using System;
using System.Collections.Generic;

[Serializable]
public class SaveData
{
    public int ram;
    public List<string> collectedMemoryIds = new List<string>();
}