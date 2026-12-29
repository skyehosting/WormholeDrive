"""The wormhole drive blocks' definitions, for the content project. Run by make_content.py."""
import sys,os,json,re
H=os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0,H)
import parts
from definitions import CATEGORIES,CB,COMPOSITE,PREFAB,SLOT_BLOCK,SLOT_BREAK,SLOT_MODEL,TERMINAL,BuildStages,DefinitionFolder,G,base,dummy,strip,tags,unq
OUT=sys.argv[1]; ICON=sys.argv[2]
VRM="C:/Program Files (x86)/Steam/steamapps/common/SpaceEngineers2/GameData/Vanilla/Content/Blocks/JumpDrive/750/Model/Base/Fractured/JumpDrive_750_Fractured.vrm"
BODY='{G}cd86f328-603a-4a6f-b825-661a74d232ce'; FRACT='{G}4bd22091-cf7c-44c6-8a1d-1b7c3c6f8339'; DEFORM='{G}6ca37fdd-dbd3-4043-9c93-79ba16350cdb'
ROT={'RotorMain':'9dee210b-81b9-4728-bfe4-0aa6196f817f','Rotor1':'a019e942-5b99-450b-9cde-c20fd1f4197b','Rotor2':'f0ccd56e-8689-449e-9e4d-8f4f2779829d','Rotor3':'304c6dec-f67e-4a3d-a3d8-4d09d5febe93'}
# THE ONE SWITCH between the big drive's two looks: 'needle' is our own model (needle/), 'jumpdrive' the makers' unused jump drive.
# Ships don't notice: outside, cells, weight, price, mount faces and pieces are the same (tools/contentcheck proves it for either).
LOOK=os.environ.get('WORMHOLE_MODEL','needle')
defs=DefinitionFolder(OUT,json.load(open(os.path.join(H,'recipes.json'),encoding='utf-8')),SUBCATEGORY:=sys.argv[3]); write,recipe=defs.write,defs.recipe
# --- our own model: its files, and each ring as a carriage that slides with a rotor in it that turns
RING_AT={}
if LOOK=='needle':
    from needle.asset_files import NeedleDrive
    needle=NeedleDrive(os.path.join(OUT,'Needle')); BODY,DEFORM,FRACT=needle.whole,needle.dented,needle.broken; ROT={}
    for i,ring in enumerate(needle.rings,1):
        n=f'WormholeDrive_Ring{i}'; way=1 if i%2 else -1
        rotor=defs.moving_part(n+'Rotor',needle.moving(ring['rotor']),('InfiniteRotationAnimation',{'RotationAxis':dict(X=0,Y=0,Z=way),'AngularSpeed':(40,28,20,28,40)[i-1],'AngularSpeedup':15,'AngularSlowdown':10,'VariableAngularInterpolatedSpeed':360}))
        defs.moving_part(n,needle.moving('Needle_Carriage'),('InfiniteTranslationAnimation',{'Velocity':dict(X=0,Y=0,Z=(0.07,0.055,0.045,0.06,0.065)[i-1]),'Distance':ring['slide'],'Speedup':0.05,'Slowdown':0.05}),rotor)
        ROT[f'Ring{i}']=G(n); RING_AT[f'Ring{i}']=tuple(0.125+v for v in ring['at'])
# --- dummies types + sub parts
for r in ROT: write('WormholeDrive_'+r+'_DummyType','VRage:Keen.VRage.Core.Model.DummyTypeDefinitionObjectBuilder',{})
names=[x for x in (needle.broken_parts if LOOK=='needle' else dict.fromkeys(parts.parts(VRM))) if re.fullmatch(r'Fracture_\d\d(_[A-Za-z]+)?-[A-Za-z0-9_]+',x) and x.count('Fracture_')==1]
rotorParts=[n for n in names if 9<=int(n[9:11])<=(13 if LOOK=='needle' else 15)]  # stand still where they are while the moving ones are away
if LOOK=='needle': rotorParts+=needle.dented_rings
write('WormholeDrive_ConditionalSubParts','Game2:Keen.Game2.Client.WorldObjects.CubeBlocks.Effects.ConditionalSubPartsDefinitionObjectBuilder',
 {'SubParts':{G('WormholeDrive_'+r+'_DummyType'):p for r,p in ROT.items()},
  'MeshPartsToHideWhenActive':[{'Key':G('hide'+n),'Value':n} for n in rotorParts]})
# --- model
dummies=[dummy(r,G('WormholeDrive_'+r+'_DummyType'),RING_AT.get(r,(0.125,0.125,0.125))) for r in ROT]+[
 dummy('Particles','e9f28118-a0cf-4c6c-b6ad-2e0719e6cf5a',(0.125,0.125,0.125)),
 dummy('ConstructionParticles','82c73d56-c77f-4ba7-a0a5-7f1438dd576b',(0.125,0.125,0.125)),
 dummy('ExplosionCentre','71e91ef6-11a4-4ba2-b034-9c8f77bee482',(0.125,0.125,0.125)),
]+([dummy(n,TERMINAL,tuple(0.125+v for v in p['at']),p['size']) for n,p in sorted(needle.places.items())] if LOOK=='needle' else
 # TODO in game / editor: exact spot of the terminal panel on the body (Terminal_LOD0 object of the fbx)
 [dummy('Terminal_01',TERMINAL,(0.125,0.125,-3.6),(0.6,0.6,0.2))])
SKIN=('PaintedMetalColorable','PaintedMetalDarker','BrushedMetal','Chrome','MetalDull')
write('WormholeDrive_BlockModel','Game2:Keen.Game2.Simulation.WorldObjects.CubeBlocks.Models.BlockModelComponentDefinitionObjectBuilder',
 {'Model':BODY,'Dummies':dummies,'FractureModel':FRACT,'DamagedModel':DEFORM,
  'BuildProgressModels':BuildStages().of(names,SKIN,BODY,FRACT,LOOK=='needle'),
  'DamagedReplacementModels':[],'FractureReplacementModels':[]})
write('WormholeDrive_Breakable',CB+'BreakableBlockDefinitionObjectBuilder',{'CriticalFractures':[{'Id':'Fracture_14'},{'Id':'Fracture_15'}]})
# --- build menu + recipe + block definition
# A tile in the G menu is a block group. Its search reads the group's own name and the names of the blocks of its first kind, no others: so the
# drives need groups of their own, and what players type for one of them has to be in its group's name (make_content.py). In them are the drives
# with models of their own (drives/line_up.py): one tile for the three classes, one for their Prototechs, one for the station machines. The first three, large, small and station, have left the menu for them, and stay in the
# game for what is built or saved with them: their kinds are in no group of the menu, but still unlocked.
write('WormholeDrive_BlockGroup',CATEGORIES+'BlockGroupDefinitionObjectBuilder',{'Name':'WormholeDriveTile','Order':0,'Subcategories':[{'Key':G('sub'),'Value':SUBCATEGORY}],'BlockKinds':[]})
write('WormholePrototech_BlockGroup',CATEGORIES+'BlockGroupDefinitionObjectBuilder',{'Name':'WormholePrototechTile','Order':0,'Subcategories':[{'Key':G('subWormholePrototech'),'Value':SUBCATEGORY}],'BlockKinds':[]})
write('WormholeDrive_BlockKind',CATEGORIES+'BlockKindDefinitionObjectBuilder',{'Name':'WormholeDrive','Description':'WormholeDriveDescription','OrderingPriority':0,'BlockGroups':[{'Key':G('grpOwn'),'Value':G('WormholeDrive_OwnGroup')}]})
defs.own_group('WormholeDrive')
recipe('WormholeDrive_Recipe','Large')
b=base('b3c2c4c7-3ebe-44b7-9ebf-a9906897621f')
b.update({'UIData':{'Name':'WormholeDrive','Icon':'{G}'+ICON},'Recipe':G('WormholeDrive_Recipe'),'BlockKind':G('WormholeDrive_BlockKind'),'PCU':100,
 'ConsumedResource':{'Type':'bcded093-f5c0-4997-af3a-a6fbd853ad66','Amount':50},'ConsumptionPriority':{'Priority':4},'MountPointsGroupsPerDirection':{}})
write('WormholeDrive_Block',CB+'PowerableBlockDefinitionObjectBuilder',b)
# --- compositions and prefabs
PERM,OURS,ANIM,SUB=G('slotPermissions'),G('slotDrive'),G('slotAnim'),G('slotSubparts')
own={SLOT_BLOCK:'WormholeDrive_Block',SLOT_MODEL:'WormholeDrive_BlockModel',SLOT_BREAK:'WormholeDrive_Breakable'}
anim=(ANIM,'Game2:Keen.Game2.Simulation.GameSystems.RigidAnimations.FunctionalBlockAnimationControllerComponent',None,'FunctionalBlockAnimationControllerComponent')
defs.composition('WormholeDrive_ServerComposition','d6b1a072-ef93-47fe-836d-165b00dac2dc',own,[(PERM,CB+'BlockPermissionsComponent',None,'BlockPermissionsComponent'),anim])
defs.composition('WormholeDrive_ClientComposition','5931874e-15e7-4b21-aee9-68a125b76778',own,[(SUB,'Game2:Keen.Game2.Client.WorldObjects.CubeBlocks.Effects.ConditionalSubPartsComponent',G('WormholeDrive_ConditionalSubParts'),'ConditionalSubPartsComponent'),anim])
defs.prefab('WormholeDrive_Server','1fa87190-7256-4125-9fda-29ce92b98f86','WormholeDrive_ServerComposition',[(PERM,{'$Type':CB+'BlockPermissionsObjectBuilder','AccessType':None,'AccessGroup':None}),(ANIM,None)])
defs.prefab('WormholeDrive_Client','57ffe0a6-678c-4090-afc8-b344b970f474','WormholeDrive_ClientComposition',[(SUB,None),(ANIM,None)])
defs.binding('WormholeDrive')
# --- the small and the station drive: two blocks of the game's own, whole, with what they do taken out and the drive put in
STATION='WormholeStation'
write(STATION+'_BlockGroup',CATEGORIES+'BlockGroupDefinitionObjectBuilder',{'Name':STATION+'Tile','Order':0,'Subcategories':[{'Key':G('sub'+STATION),'Value':SUBCATEGORY}],'BlockKinds':[]})
write(STATION+'_BlockKind',CATEGORIES+'BlockKindDefinitionObjectBuilder',{'Name':STATION,'Description':STATION+'Description','OrderingPriority':0,'BlockGroups':[{'Key':G('grp'+STATION),'Value':G(STATION+'_OwnGroup')}]})
defs.own_group(STATION)
OUT_OF_IT=('.GyroscopeComponent','.GravityGeneratorComponent','.LcdMultiPanelComponent','.LcdPanelSurfaceRenderComponent')
def variant(name,cost,kind,donor):
    block,server,client,serverPrefab,clientPrefab=donor
    recipe(name+'_Recipe',cost)
    d=strip(base(block)); d.update({'UIData':{'Name':name,'Icon':d['UIData']['Icon']},'Recipe':G(name+'_Recipe'),'BlockKind':G(kind),'PCU':100,
      'ConsumedResource':{**d['ConsumedResource'],'Amount':50},'ConsumptionPriority':{'Priority':4}})
    d.pop('PlacerDefinition',None); write(name+'_Block',CB+'PowerableBlockDefinitionObjectBuilder',d)
    for end,c,p in (('Server',server,serverPrefab),('Client',client,clientPrefab)):
        v=strip(base(c)); gone={e['Key'] for e in v['Components'] if e['Value']['Type'].endswith(OUT_OF_IT)}
        v['Components']=[e for e in v['Components'] if e['Key'] not in gone]
        for e in v['Components']:
            if e['Key']==SLOT_BLOCK: e['Value']['Definition']=G(name+'_Block')
        v['TagSlots']=tags({k:x for k,x in unq(v['TagSlots']).items() if x not in gone})
        write(f'{name}_{end}Composition',COMPOSITE,v)
        o=strip(base(p)); o['_entity']['Definition']=G(f'{name}_{end}Composition')
        o['_entity']['ObjectBuilders']=[e for e in o['_entity']['ObjectBuilders'] if e['Key'] not in gone]
        write(f'{name}_{end}',PREFAB,o)
    defs.binding(name)
variant('WormholeDriveSmall','Small','WormholeDrive_BlockKind',('eb548712-a5ee-4816-88fc-363be4ca2a27','467d7f80-fa63-4dfe-8c20-eabd29d0778d','4fe29788-1c11-4cf5-922e-ced377b7482d','4465b025-4193-407f-9a2e-b04f0e51271c','44b6257b-7d9f-41e4-bbfc-0257a52719ca'))
variant('WormholeDriveStation','Station',STATION+'_BlockKind',('7e25572d-dd59-41a4-be37-39c0ff481a14','6ed8c36c-a9db-49f7-b8db-682d0b702a47','5b4610ba-e79b-45f5-bd17-f3c01ab0e76c','ab50f673-55e2-4888-afc5-84e8e8a63e22','e85957ec-ab65-47f7-8be1-990f972173f2'))
# --- our own drives, each a block of its own (drives/)
from drives.drive_set import write_drives
print('blocks:',{n:G(n+'_Block') for n in ['WormholeDrive','WormholeDriveSmall','WormholeDriveStation']+write_drives(defs)})
print('drive slot',OURS); print(len(names),'mesh parts',len(rotorParts),'rotor;',defs.count,'files')
