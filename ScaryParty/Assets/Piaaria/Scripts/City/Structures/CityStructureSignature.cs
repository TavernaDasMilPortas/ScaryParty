using System;
using System.Collections.Generic;
using UnityEngine;
using ScaryParty.City.UrbanProps;
namespace ScaryParty.City.Structures
{
    public static class CityStructureSignature
    {
        public static uint Compute(CityStructureCatalog catalog)
        {
            uint hash=2166136261u;
            if(catalog==null)return 0;
            void Text(string value){hash=UrbanDeterminism.HashInt32(hash,CityStructurePlacement.StableSeed(value,0));}
            void Value(float v){hash=UrbanDeterminism.HashFloatQuantized(hash,v);}
            void Vector(Vector3 v){Value(v.x);Value(v.y);Value(v.z);}
            void Piece(CityPiece p)
            {
                if(p==null){Text("null");return;}
                Text(p.id);Value(p.available?1:0);Value(p.CanUse(catalog.allowPlaceholders)?1:0);Value((int)p.physics);Value(p.mass);
                foreach(var c in p.colliders){Value((int)c.kind);Vector(c.localCenter);Vector(c.localSize);Value(c.radius);Value(c.height);Value(c.isTrigger?1:0);}
                foreach(var a in p.anchors){Text(a.anchorName);Vector(a.localPosition);Vector(a.localEulerAngles);}
            }
            Value(catalog.allowPlaceholders?1:0);Value(catalog.parcelProbability);
            var presets=new List<CityStructurePreset>(catalog.presets);presets.RemoveAll(p=>p==null || !p.generate);presets.Sort((a,b)=>string.CompareOrdinal(a.id,b.id));
            foreach(var p in presets)
            {
                Text(p.id);Value((int)p.kind);Value((int)p.assembly);Value(p.allowOwnPlaceholders?1:0);Value(p.adaptToLot?1:0);Value(p.lotSize.x);Value(p.lotSize.y);Value(p.frontRecess);Value(p.floors);Value(p.minFloors);Value(p.maxFloors);Value(p.requireShopfront?1:0);Value((int)p.awningMode);Value(p.reserveSolidWallForAttachment?1:0);Value(p.preferGarage?1:0);Value(p.preferDoubleDoor?1:0);Value(p.weight);Value(p.maxPerCity);Value(p.deliveries?1:0);Vector(p.entrance);Vector(p.delivery);Vector(p.roofAnchor);
                if(p.zones!=null)foreach(var z in p.zones)Value((int)z);
                foreach(var part in p.parts){Text(part.id);Value(part.required?1:0);Value((int)part.placementMode);Value(part.inheritBuildingPalette?1:0);Value(part.minCount);Value(part.maxCount);Value(part.repeatSpacing);Value(part.positionJitter);Value(part.yawJitter);Vector(part.position);Vector(part.rotation);Value(part.scale);Piece(part.piece);}
                if(p.modularProfile!=null)Text(JsonUtility.ToJson(p.modularProfile));
            }
            var rules=new List<CityPropRule>(catalog.props);rules.RemoveAll(r=>r==null || !r.generate);rules.Sort((a,b)=>string.CompareOrdinal(a.id,b.id));
            foreach(var r in rules){Text(r.id);Value((int)r.location);Value(r.footprint.x);Value(r.footprint.y);Value(r.spacing);Value(r.maxCount);Value(r.connectWires?1:0);Value(r.maxWireSpan);Text(r.wireAnchor);Piece(r.piece);}
            return hash;
        }
    }
}
