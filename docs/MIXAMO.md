# Optional: Mixamo animations

The game ships with CC0 animations from Quaternius (idle, walk, run, shoot, sword slash, roll, hit, death, wave, clap) and procedural dancing on the music beat. Mixamo clips are **optional**. Their licence allows use in your game but not redistribution of the raw files, so they must **never be committed**.

1. Sign in at https://www.mixamo.com with your Adobe account.
2. Download the clips you want, for example "Hip Hop Dancing", "Samba Dancing", "Breakdance Freezes" or "Shuffling". Use format FBX for Unity, "Without Skin", 30 fps.
3. Put the files into `Assets/_Project/ThirdParty/Mixamo/`. This folder is git-ignored; see `.gitignore`.
4. In Unity, select the FBX files. Under Rig, choose Humanoid; under Animation, enable Loop Time.
5. To use them, map the clips in `Assets/_Project/Scripts/Art/Characters/CharacterAnimator.cs` (`Clip.Dance`). The Quaternius models use Legacy animation, so humanoid retargeting needs those models to be re-imported as Humanoid. This was **not** done tonight; the procedural dance is used instead.
