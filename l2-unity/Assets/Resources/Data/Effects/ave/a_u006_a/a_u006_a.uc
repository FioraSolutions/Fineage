class a_u006_a extends Emitter;

defaultproperties
{
     Begin Object Class=MeshEmitter Name=MeshEmitter8
         StaticMesh=StaticMesh'FX_M_S.fx_hold.FX_head_plane20'
         UseMeshBlendMode=False
         RenderTwoSided=True
         ColorScale(0)=(Color=(B=255,G=255,R=255,A=255),RelativeTime=0.000000)
         ColorScale(1)=(Color=(B=79,G=79,R=79,A=255),RelativeTime=1.000000)
         ColorMultiplierRange=(X=(Min=0.150000,Max=0.150000),Y=(Min=0.100000,Max=0.100000),Z=(Min=0.100000,Max=0.100000))
         Opacity=0.600000
         FadeOutStartTime=0.980000
         FadeOut=True
         FadeInEndTime=0.220000
         FadeIn=True
         MaxParticles=3
         Name="MeshEmitter8"
         StartLocationOffset=(X=0.000000,Y=0.000000,Z=-2.000000)
         SpinParticles=True
         SpinCCWorCW=(X=1.000000,Y=1.000000,Z=1.000000)
         StartSpinRange=(X=(Min=0.000000,Max=1.000000),Y=(Min=0.000000,Max=0.000000),Z=(Min=0.000000,Max=0.000000))
         UseSizeScale=True
         UseRegularSizeScale=False
         SizeScale(0)=(RelativeSize=1.000000,RelativeTime=0.000000)
         SizeScale(1)=(RelativeSize=0.800000,RelativeTime=0.270000)
         SizeScale(2)=(RelativeSize=0.700000,RelativeTime=0.540000)
         SizeScale(3)=(RelativeSize=0.500000,RelativeTime=1.000000)
         StartSizeRange=(X=(Min=3.500000,Max=3.500000),Y=(Min=3.500000,Max=3.500000),Z=(Min=3.500000,Max=3.500000))
         InitialParticlesPerSecond=100.000000
         DrawStyle=PTDS_AlphaBlend
         LifetimeRange=(Min=2.000000,Max=2.000000)
         StartVelocityRange=(X=(Min=0.000000,Max=0.000000),Y=(Min=0.000000,Max=0.000000),Z=(Min=1.200000,Max=1.200000))
     End Object
     Emitters(0)=MeshEmitter'MeshEmitter8'
     Begin Object Class=MeshEmitter Name=MeshEmitter13
         StaticMesh=StaticMesh'FX_M_S.fx_hold.FX_head_plane07'
         UseMeshBlendMode=False
         RenderTwoSided=True
         Acceleration=(X=0.000000,Y=0.000000,Z=1.000000)
         ColorScale(0)=(Color=(B=255,G=255,R=255,A=255),RelativeTime=0.000000)
         ColorScale(1)=(Color=(B=255,G=255,R=255,A=255),RelativeTime=1.000000)
         FadeOutStartTime=0.760000
         FadeOut=True
         FadeInEndTime=0.640000
         FadeIn=True
         MaxParticles=3
         Name="MeshEmitter13"
         StartLocationOffset=(X=0.000000,Y=0.000000,Z=4.000000)
         SpinParticles=True
         StartSpinRange=(X=(Min=-1.000000,Max=1.000000),Y=(Min=0.000000,Max=0.000000),Z=(Min=0.000000,Max=0.000000))
         UseSizeScale=True
         UseRegularSizeScale=False
         SizeScale(0)=(RelativeSize=1.000000,RelativeTime=0.000000)
         SizeScale(1)=(RelativeSize=0.800000,RelativeTime=0.150000)
         SizeScale(2)=(RelativeSize=0.500000,RelativeTime=0.400000)
         SizeScale(3)=(RelativeSize=0.300000,RelativeTime=1.000000)
         StartSizeRange=(X=(Min=1.500000,Max=1.500000),Y=(Min=1.500000,Max=1.500000),Z=(Min=1.500000,Max=1.500000))
         LifetimeRange=(Min=2.000000,Max=2.000000)
     End Object
     Emitters(1)=MeshEmitter'MeshEmitter13'
     AutoDestroy=True
     Physics=PHYS_Trailer
     bNoDelete=False
     bTrailerSameRotation=True
     bTrailerPrePivot=True
     Tag="Emitter"
}
[write_lineageeffect_uc] done ok=1 fail=0
