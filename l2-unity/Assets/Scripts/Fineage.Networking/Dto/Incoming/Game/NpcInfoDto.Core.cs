using UnityEngine;

public partial class NpcInfoDto : IWireDto
{
    public NpcInfoDto()
    {
        Identity = new EntityIdentity();
        Status = new NpcStatusInterlude();
        Stats = new PlayerStats();
        Appearance = new Appearance();
    }

    public void ReadFrom(PacketReader reader)
    {

        //set Default need change 
        Stats.Level = 1;
        Status.SetHp(100);
        Stats.MaxHp = 100;

        //Debug.Log("пїЅпїЅпїЅпїЅпїЅпїЅпїЅпїЅ пїЅпїЅпїЅпїЅпїЅпїЅпїЅпїЅпїЅ пїЅпїЅпїЅпїЅпїЅпїЅ NPCINFOOO");
        int objectId = reader.ReadI();
        Identity.Id = objectId;
        Identity.NpcId = reader.ReadI() - 1000000; // npctype id (-1000000)

        if(Identity.NpcId == 31775)
        {
            // Debug.Log(" object NpcInfo 1 " + objectId);
        }

        int isAttackable = reader.ReadI();
        int x = reader.ReadI();
        int y = reader.ReadI();
        int z = reader.ReadI();
        Identity.SetL2jPos(x, y, z);
        float heading = reader.ReadI();

        Identity.OrigHeading = VectorUtils.HeadingToUnityQuaternionForNpc(heading);
        Identity.Heading = Quaternion.Euler(0, Identity.OrigHeading, 0);

        int empty = reader.ReadI();

        if (Identity.NpcId == 31775)
        {
            // Debug.Log(" object NpcInfo  object 2 " + objectId);
        }

        Stats.MAtkSpd = reader.ReadI();
        Stats.PAtkSpd= reader.ReadI();
        //int runSpeed = reader.ReadI();
        Stats.BaseRunSpeed = reader.ReadI();
        Stats.BaseWalkingSpeed = reader.ReadI();
        int swimRunSpd = reader.ReadI();
        int swimWalkSpd = reader.ReadI();
        int flyRunSpd = reader.ReadI();
        int flyWalkSpd = reader.ReadI();
        //Stats.WalkSpeed = reader.ReadI();
        int flyRunSpd2 = reader.ReadI();
        int flyWalkSpd2 = reader.ReadI();
        double moveMultiplier = reader.ReadD();

        Stats.WalkRealSpeed = GetRealSpeed(Stats.BaseWalkingSpeed, (float)moveMultiplier);
        Stats.RunRealSpeed = GetRealSpeed(Stats.BaseRunSpeed, (float)moveMultiplier);

        double atkSpeedMultiplier = reader.ReadD();
        //Stats.PAtkRealSpeed = GetRealSpeed(Stats.PAtkSpd, (float)atkSpeedMultiplier);
        Stats.PAtkRealSpeed = GetRealSpeed(Stats.PAtkSpd, 1);
        double collisionRadius = reader.ReadD();
        double collisionHeight = reader.ReadD();
        int _rhand = reader.ReadI();
        int _chest = reader.ReadI();
        int _lhand = reader.ReadI();
        Appearance.RHand = _rhand;
        Appearance.LHand = _lhand;
        byte empty2 = reader.ReadB(); // name above char 1=true ... ??
                               // _info.Appearance.Running = isRunning == 1;
        Identity.IsRunning = reader.ReadB() == 1;
        //byte isRunning = reader.ReadB();
        byte isInCombat = reader.ReadB();
        byte sAlikeDead = reader.ReadB();
        Identity.SummonState = reader.ReadB();
        Identity.Name = reader.ReadOtherS();
        Identity.Title = reader.ReadOtherS();
        reader.ReadI();// Title color 0=client default
        reader.ReadI(); // pvp flag
        reader.ReadI(); // karma
        int abnormalVisualEffects = reader.ReadI();
        Appearance.AbnormalVisualEffectMask = unchecked((uint)abnormalVisualEffects);
        int clanId = reader.ReadI();
        int clanCrest = reader.ReadI();
        reader.ReadI();
        int allyCrest = reader.ReadI();
        Identity.ClanId = clanId;
        Identity.ClanCrestId = clanCrest;
        Identity.AllyCrestId = allyCrest;
        byte insideZone = reader.ReadB(); //(_npc.isInsideZone(ZoneId.WATER) ? 1 : _npc.isFlying() ? 2 : 0); // C2
        Identity.InsideZone = insideZone;
        byte teamId = reader.ReadB();
        double _collisionRadius = reader.ReadD();
        double _collisionHeight = reader.ReadD();
        Appearance.CollisionHeight = (float)_collisionHeight;
        Appearance.CollisionRadius = (float)_collisionRadius;
        int _enchantEffect = reader.ReadI();
        int isFlying = reader.ReadI();
        Identity.ServerReportsFlying = isFlying != 0;

        if (Identity.NpcId == 31775)
        {
            // Debug.Log(" object NpcInfo  object 3 " + objectId);
        }

        //Debug.Log("пїЅпїЅпїЅпїЅпїЅпїЅпїЅпїЅпїЅ пїЅпїЅпїЅпїЅпїЅпїЅпїЅпїЅпїЅ пїЅпїЅпїЅпїЅпїЅпїЅ NPCINFOOO NPCID " + Identity.NpcId);
    }
}
