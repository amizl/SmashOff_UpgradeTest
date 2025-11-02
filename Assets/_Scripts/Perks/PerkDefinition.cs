using System.Collections.Generic;           
using UnityEngine;                          
                                            
public class PerkDefinition : MonoBehaviour 
{                                           
    public GameObject perkPrefab; // New!   
                                            
    [Header("Basic Info")]                  
    public string perkId;                   
    public string displayName;              
    public Sprite icon;                     
    
    [Header("Who can use it?")]             
    public List<string> applicableUnits = new List<string>();                 
}
