using System.Collections.Generic;
using UnityEngine;

// GRUDGE - One arena: its name, look, enemies, waves and Nemesis.
// The files are in Assets/Resources/Arenas (Arena1, Arena2). Edit them in the Inspector to rename an
// arena or its boss, or to change the waves. To add an arena: duplicate Arena2 and give it the next number.
[CreateAssetMenu(menuName = "Grudge/Arena", fileName = "Arena3")]
public class ArenaDef : ScriptableObject
{
    public enum Look { SceneCourtyard, Jungle }

    [System.Serializable]
    public class Wave
    {
        [Tooltip("How many of First Enemy.")] public int first;
        [Tooltip("How many of Second Enemy.")] public int second;
    }

    [Header("Names")]
    [Tooltip("1, 2, 3... Sets the order on the main screen. Each number has its own Nemesis save, so don't renumber a released arena.")]
    public int number = 1;
    public string arenaName = "Sun Courtyard";
    [Tooltip("The Nemesis's name on the main screen.")]
    public string nemesisName = "Overlord";
    [Tooltip("The Nemesis's name during the fight, on the end screen and in the Dossier.")]
    public string hudName = "GRUDGE";

    [Header("Enemies (empty = the ones on the WaveSpawner in the scene)")]
    public Enemy firstEnemy;
    public Enemy secondEnemy;
    public List<Wave> waves = new List<Wave>();

    [Header("Nemesis (empty = the one on the NemesisDirector in the scene)")]
    public Nemesis nemesisPrefab;

    [Header("Look")]
    [Tooltip("SceneCourtyard = the arena placed in the scene. Jungle = built by ArenaStage.")]
    public Look look = Look.SceneCourtyard;
    public Texture2D floor;
    public Texture2D outerGround;
    [Tooltip("Jungle only: grass and river banks around the walls.")] public Texture2D surroundings;
    [Tooltip("Jungle only: the moving water.")] public Texture2D water;
    [Tooltip("Jungle only: how fast the river flows, in metres per second.")] public float waterSpeed = 1.2f;
    public Color sunColor = new Color(1f, 0.92f, 0.8f);
    public float sunIntensity = 2f;
    [Tooltip("Voxel models built behind the menu, so the first one of each doesn't stall the fight.")]
    public string[] prewarmModels = new string[0];
}
