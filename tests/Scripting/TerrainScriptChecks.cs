using Wagang.Original;
using Wagang.Rules;
using static BattleFixture;

internal static class TerrainScriptChecks
{
    internal static void Run(string directory)
    {
        CheckFirePatches(directory);
        CheckTerrainPatchPictures(directory);
        CheckGatePresentation(directory);
    }

    private static void CheckFirePatches(string directory)
    {
        var ladders = new CampaignSession(directory,109,[new(0,15)]);
        var burningLadders = EexScenario.Load(directory,109).Scenes[1].Single(s => s.Body.Any(o => o.Offset == 0x12510));
        Play(ladders,burningLadders,1);
        (int X,int Y)[] cells = [(7,3),(6,3)];
        var movement = new MovementRange(ladders.Data.Families);
        var mover = new MovementProfile(ladders.Actor(0).Data.Family,false,false,false,false);
        void CheckLadders(CampaignSession battle) =>
            Check(battle.Flags.Contains(11) && cells.All(c => battle.Terrain(c) == 26 &&
                movement.TerrainCost(battle.Map,c,mover) == 255), "S_54 burned ladders block movement");
        CheckLadders(ladders);

        using var files = new TestFiles();
        string path = files.PathFor();
        ladders.Save(path);
        CheckLadders(CampaignSession.FromSave(directory,path));
        var oldChanges = ladders.TerrainPatches.Changes.Select(change =>
            change.Patch == 0 && cells.Contains(change.Cell) ? change with { After = 0 } : change).ToArray();
        foreach (var cell in cells) ladders.World.SetTerrain(cell.X,cell.Y,0);
        ladders.TerrainPatches.Restore(oldChanges);
        CheckLadders(ladders);
        ladders.Save(path);
        CheckLadders(CampaignSession.FromSave(directory,path));

        var opening = new CampaignSession(directory,115,[new(0,15)]);
        var fires = EexScenario.Load(directory,115).Scenes[0].SelectMany(s => s.Body)
            .Where(o => o is { Code: 0x58, Args: [0,0,23,..] }).ToArray();
        Play(opening,new("opening fires",[],fires),1);
        Check(fires.Length == 5 && fires.All(o => opening.Terrain((o.Args[3],o.Args[4])) == 26),
            "S_57 opening patches use the same fire terrain as ordinary ignition");

        var repeated = new CampaignSession(directory,73,[new(0,15)]);
        var repeatedFires = EexScenario.Load(directory,73).Scenes[1].SelectMany(s => s.Body)
            .Where(o => o.Offset is 0x5363b or 0x5366f).ToArray();
        Play(repeated,new("repeated fire",[],repeatedFires),1);
        Check(repeatedFires.Length == 2 && repeated.TerrainPatches.Changes.Single() == new TerrainChange((35,12),0,26,26),
            "S_36 repeated ignition replaces the fire record and remembers the most recent prior terrain");
        Play(repeated,new("undo repeated fire",[],[new(0,0x21,[35,12,1,0,1])]),1);
        Check(repeated.TerrainPatches.Changes.Count == 0 && repeated.Terrain((35,12)) == 26,
            "undo restores the terrain immediately before the last ignition");

        var steps = Play(repeated,new("fire timing",[],[new(0,0x21,[0,0,0,0,0]),new(0,0x21,[1,0,0,0,1])]),1);
        Check(steps.Select(step => (step.Kind,step.Value)).SequenceEqual([
                (SceneOp.ChangeTerrain,0),(SceneOp.TerrainSound,0),(SceneOp.TerrainDelay,1),(SceneOp.ChangeTerrain,0)]),
            "visible ignition holds one tick after its sound and quiet ignition does not wait");
    }

    private static void CheckTerrainPatchPictures(string directory)
    {
        var bridges = new CampaignSession(directory,73,[new(0,15)]);
        var script = EexScenario.Load(directory,73).Scenes.SelectMany(s => s).SelectMany(s => s.Body);
        List<SceneStep> Drawbridge(int offset) =>
            Play(bridges,new("S_36 drawbridge",[],[script.Single(op => op.Offset == offset)]),1);
        (int X,int Y) center = (35,3), north = (35,2);
        bridges.World.Memory.Set(0,0);
        var raised = Drawbridge(0xd55c);
        Check(raised.Select(step => step.Kind).SequenceEqual([
                SceneOp.Focus,SceneOp.ChangeTerrain,SceneOp.TerrainSound,SceneOp.DrawTerrainPatch]) &&
            raised[2].Person == 16,"S_36 drawbridge sounds before redrawing without a pause");
        Check(bridges.TerrainPatches.Pictures.Count == 9 && bridges.TerrainPatches.Pictures[north] == new TerrainPicture(67,false,1),
            "S_36 drawbridge paints the nine tiles around the recorded center");

        using var saves = new TestFiles();
        var path = saves.PathFor();
        bridges.Save(path);
        var applied = bridges.TerrainPatches.Pictures;
        bridges = CampaignSession.FromSave(directory,path);
        Check(bridges.TerrainPatches.Pictures.SequenceEqual(applied),"active patch redraws after battle reload");
        Drawbridge(0x28131);
        Check(bridges.TerrainPatches.Pictures.Count == 9 && bridges.TerrainPatches.Pictures[center] == new TerrainPicture(67,true,4) &&
            !bridges.TerrainPatches.Changes.Any(change => change.Cell == center),"drawbridge undo paints the reverse image and frees its record");
        var forwardPicture = bridges.Map.RenderPatch(directory,67);
        var undoPicture = bridges.Map.RenderPatch(directory,67,undo:true);
        Check(undoPicture.Length == forwardPicture.Length && !undoPicture.SequenceEqual(forwardPicture),
            "Nima drawbridge has distinct forward and reverse images");
        bridges.Save(path);
        Check(CampaignSession.FromSave(directory,path).TerrainPatches.Pictures.Count == 0,"load only replays active terrain patches");

        var fence = new CampaignSession(directory,17,[new(0,15)]);
        var atEdge = EexScenario.Load(directory,17).Scenes.SelectMany(s => s).SelectMany(s => s.Body)
            .Single(op => op.Offset == 0xa1d1);
        Play(fence,new("S_08 map-edge patch",[],[atEdge]),1);
        Check(fence.TerrainPatches.Pictures.Count == 6 && fence.TerrainPatches.Pictures[(0,8)] == new TerrainPicture(45,false,1),
            "map-edge patch clips the destination and preserves the original source columns");
    }

    private static void CheckGatePresentation(string directory)
    {
        var battle = new CampaignSession(directory,13,[new(0,15)]);
        var placements = EexScenario.Load(directory,13).Scenes.SelectMany(scene => scene)
            .SelectMany(section => section.Body).Where(op => op.Offset is 0x4b49 or 0x4b6b).ToArray();
        void CheckGate(EexInstruction placement,bool undo,bool playsSound)
        {
            var args = (int[])placement.Args.Clone();
            args[1] = undo ? 1 : 0;
            var cell = (args[3],args[4]);
            var steps = Play(battle,new("S_06 gate presentation",[],[placement with { Args = args }]),1);
            var order = steps.Where(step => step.Kind != SceneOp.Focus)
                .Select(step => (step.Kind,step.Kind == SceneOp.TerrainSound ? step.Person : step.Value));
            Check(order.SequenceEqual(playsSound
                ? [(SceneOp.ChangeTerrain,0),(SceneOp.TerrainSound,18),(SceneOp.SoundDelay,15),(SceneOp.DrawTerrainPatch,0)]
                : [(SceneOp.ChangeTerrain,0),(SceneOp.DrawTerrainPatch,0),(SceneOp.SoundDelay,25)]),
                "gate draws after the audible wait or before the silent wait");
            Check(battle.TerrainPatches.Pictures[cell] == new TerrainPicture((byte)args[0],undo,4),
                "gate redraw uses the correct patch and direction");
        }

        CheckGate(placements[0],undo:false,playsSound:true);
        CheckGate(placements[1],undo:false,playsSound:false);
        CheckGate(placements[0],undo:true,playsSound:true);
        CheckGate(placements[1],undo:true,playsSound:false);

        var finalBattle = new CampaignSession(directory,109,[new(0,15)]);
        var finalScript = EexScenario.Load(directory,109).Scenes.SelectMany(scene => scene)
            .SelectMany(section => section.Body);
        var finalGate = finalScript.Where(op => op.Offset is 0x12988 or 0x129a2 or 0x129c4).ToArray();
        var steps = Play(finalBattle,new("S_54 hides the closing patch",[],finalGate),1);
        Check(steps.Count(step => step.Kind == SceneOp.SoundDelay) == 2 &&
            steps.All(step => step.Kind != SceneOp.DrawTerrainPatch) &&
            finalBattle.Terrain((5,9)) == 17 && finalBattle.Terrain((5,10)) == 17,
            "S_54 closes the logical gates and keeps the holds with the pictures suppressed");
    }
}
