using System;
using System.Windows;

namespace Lunaria
{
    internal static partial class Checks
    {
        internal static void CheckMatureHorizontalCarry(Companion app,PetWindow pet)
        {
            var dynamics=new MatureCarry();
            for(int i=0;i<60;i++)dynamics.Step(1.0/60,105);
            Expect(dynamics.Tuck==0 && Math.Abs(dynamics.Body)<.2,"At walking speed the mature wings stay open and the body follows lightly");
            for(int i=0;i<60;i++)dynamics.Step(1.0/60,880);
            Expect(dynamics.Tuck>.95 && dynamics.Hem<-.85,"A sustained fast carry draws in the wings and streams the skirt");
            for(int i=0;i<5;i++)dynamics.Step(1.0/60,-880);
            Expect(dynamics.Body>0 && dynamics.Hem<0 && dynamics.Tuck>.95,
                "The waist follows a reversal first while the long skirt still moves in the previous direction");
            for(int i=0;i<120;i++)dynamics.Step(1.0/60,0);
            Expect(dynamics.AtRest,"Wing and hem settle continuously after release");

            var steady=app.Art("mature-carry-steady");
            pet.BeginDrapeCheck();
            try {
                DragSamples(pet,0,0,61,0,.55);
                var slow=WeightedHem(pet.DrapePortrait());
                DragSamples(pet,61,0,465,0,.52);
                var rightFrame=pet.DrapePortrait();
                var rightHem=WeightedHem(rightFrame);
                bool right=pet.DisplayedEchoPose==DragPosture.FastRight && pet.RestPlateUnderTest==steady;
                DragSamples(pet,526,0,-500,0,.53);
                var leftFrame=pet.DrapePortrait();
                var leftHem=WeightedHem(leftFrame);
                bool left=pet.DisplayedEchoPose==DragPosture.FastLeft && pet.RestPlateUnderTest==steady;
                Expect(right && left && rightHem.X<slow.X-1.5 && rightHem.X<leftHem.X-5 &&
                    OuterHemFits(rightFrame,true) && OuterHemFits(leftFrame,false),
                    "The same lowered hands are kept during slow, fast, and reversed drags while the rendered train trails each direction");
                DragSamples(pet,26,0,0,-185,.40);
                bool up=pet.DisplayedEchoPose==DragPosture.Lift && pet.DrapeCheckOffset.Y>0;
                DragSamples(pet,26,-185,0,205,.45);
                Expect(up && pet.DisplayedEchoPose==DragPosture.Drop && pet.DrapeCheckOffset.Y<0,
                    "The mature vertical lifting and lowering reactions remain available");
            }finally{pet.ReleaseDrapeCheck();}
            PumpUntil(()=>!pet.HasDrape,"settle after vertical carry",3000);
            pet.BeginDrapeCheck();
            try{DragSamples(pet,0,0,480,0,.54);}
            finally{pet.ReleaseDrapeCheck();}
            Expect(pet.RestPlateUnderTest==steady && pet.DisplayedEchoPose==DragPosture.Land,
                "Releasing a mature horizontal carry preserves its low hand position and residual motion");
            PumpUntil(()=>!pet.HasDrape && pet.RestPlateUnderTest==app.Art("idle"),"return to rest after horizontal carry",3600);
        }
    }
}
