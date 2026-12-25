using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Plays a voice line made by Verbalize and moves a mouth in time with it. It needs no other package: copy this file into a
/// Unity project, add it to a character, fill in the face or the mouth, and call Play with the line's sound and its
/// ".visemes.json" file.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class VerbalizeVisemePlayer : MonoBehaviour
{
    /// <summary> One mouth shape: the sounds it is for, and how it looks in 3D or in 2D. </summary>
    [Serializable]
    public class MouthShape
    {
        /// <summary> A name to recognise it by. </summary>
        public string name;
        /// <summary> The viseme numbers that use this shape. </summary>
        public int[] visemeIds;
        /// <summary> For a 3D face: the name of the blend shape to raise. Leave it empty for a closed mouth. </summary>
        public string blendShape;
        /// <summary> For a 2D face: the picture of the mouth. </summary>
        public Sprite sprite;

        /// <summary> Makes a shape for some sounds. </summary>
        /// <param name="name">Its name, also used as the name of its blend shape.</param>
        /// <param name="visemeIds">The viseme numbers that use it.</param>
        public MouthShape(string name, params int[] visemeIds)
        {
            //  A closed mouth is the face at rest, so it needs no blend shape.
            this.name = name;
            this.visemeIds = visemeIds;
            blendShape = name == "Rest" ? "" : name;
        }
    }

    /// <summary> One mouth shape in the file. The names match the file's. </summary>
    [Serializable]
    private class VisemeEntry
    {
        public int offsetMs;
        public int visemeId;
    }

    /// <summary> The file's layout. The names match the file's. </summary>
    [Serializable]
    private class VisemeFile
    {
        public string visemeSet;
        public List<VisemeEntry> visemes;
    }

    [Header("Fill in one of these")]
    [Tooltip("The mesh with the mouth's blend shapes, for a 3D face.")]
    public SkinnedMeshRenderer face;
    [Tooltip("The picture of the mouth, for a 2D face.")]
    public SpriteRenderer mouth;

    [Header("How the mouth moves")]
    [Tooltip("How far a blend shape opens, from 0 to 100.")]
    [Range(0, 100)] public float strength = 100;
    [Tooltip("How many seconds a blend shape takes to open or close fully.")]
    [Min(0)] public float blendSeconds = 0.08f;

    /// <summary>
    /// Which mouth shape each viseme number uses. The numbers of Windows' voices ("sapi5") and of Azure's ("azure") mean nearly
    /// the same, so this one table suits both. Change the names to those of your own blend shapes.
    /// </summary>
    public List<MouthShape> shapes = new List<MouthShape>
    {
        new MouthShape("Rest", 0),
        new MouthShape("Open", 1, 2, 9, 11),
        new MouthShape("Round", 3, 8, 10),
        new MouthShape("Middle", 4, 5, 12, 20),
        new MouthShape("Wide", 6, 15),
        new MouthShape("Pucker", 7, 13, 16),
        new MouthShape("Tongue", 14, 17, 19),
        new MouthShape("LipTeeth", 18),
        new MouthShape("LipsClosed", 21),
    };

    private AudioSource source;
    private List<VisemeEntry> entries = new List<VisemeEntry>();
    private int position = -1;
    private bool isPlaying;

    /// <summary> The viseme number the mouth shows now; 0 is a closed mouth. </summary>
    public int CurrentVisemeId { get; private set; }

    /// <summary> Plays a line and moves the mouth with it. </summary>
    /// <param name="clip">The line's sound.</param>
    /// <param name="visemes">The line's ".visemes.json" file.</param>
    public void Play(AudioClip clip, TextAsset visemes)
    {
        //  Read the mouth shapes, then start the sound.
        Stop();
        entries = JsonUtility.FromJson<VisemeFile>(visemes.text).visemes ?? new List<VisemeEntry>();
        source.clip = clip;
        source.Play();
        isPlaying = true;
    }

    /// <summary> Stops the line and closes the mouth. </summary>
    public void Stop()
    {
        //  Go back to the start, with the mouth at rest.
        if (source == null) { source = GetComponent<AudioSource>(); }
        source.Stop();
        Finish();
    }

    /// <summary> Finds the sound player when the character appears. </summary>
    private void Awake()
    {
        source = GetComponent<AudioSource>();
    }

    /// <summary> Moves the mouth a little in every frame. </summary>
    private void Update()
    {
        if (isPlaying)
        {
            //  Close the mouth when the sound is over. A paused sound keeps its place, so it is not over.
            if (!source.isPlaying && source.timeSamples == 0) { Finish(); }
            else
            {
                //  Follow the sound's own clock, so the mouth never drifts away from it.
                float milliseconds = source.timeSamples * 1000f / source.clip.frequency;
                while (position + 1 < entries.Count && entries[position + 1].offsetMs <= milliseconds)
                {
                    position++;
                    SetViseme(entries[position].visemeId);
                }
            }
        }
        BlendFace();
    }

    /// <summary> Ends the line with a closed mouth. </summary>
    private void Finish()
    {
        isPlaying = false;
        position = -1;
        SetViseme(0);
    }

    /// <summary> Changes the mouth to the shape of a viseme. </summary>
    /// <param name="visemeId">The viseme's number.</param>
    private void SetViseme(int visemeId)
    {
        //  Show the picture at once; the blend shapes follow smoothly.
        CurrentVisemeId = visemeId;
        MouthShape shape = FindShape(visemeId);
        if (mouth != null && shape != null && shape.sprite != null) { mouth.sprite = shape.sprite; }
    }

    /// <summary> Moves every blend shape towards where it should be. </summary>
    private void BlendFace()
    {
        if (face == null || face.sharedMesh == null) { return; }

        //  Raise the current shape and lower all the others.
        MouthShape current = FindShape(CurrentVisemeId);
        float step = blendSeconds <= 0 ? 100 : 100 * Time.deltaTime / blendSeconds;
        foreach (MouthShape shape in shapes)
        {
            int index = string.IsNullOrEmpty(shape.blendShape) ? -1 : face.sharedMesh.GetBlendShapeIndex(shape.blendShape);
            if (index < 0) { continue; }
            float target = shape == current ? strength : 0;
            face.SetBlendShapeWeight(index, Mathf.MoveTowards(face.GetBlendShapeWeight(index), target, step));
        }
    }

    /// <summary> Finds the mouth shape of a viseme. </summary>
    /// <param name="visemeId">The viseme's number.</param>
    /// <returns>The shape, or null if the table has none for it.</returns>
    private MouthShape FindShape(int visemeId)
    {
        //  Look for the number in each shape's list.
        return shapes.Find(shape => Array.IndexOf(shape.visemeIds, visemeId) >= 0);
    }
}
