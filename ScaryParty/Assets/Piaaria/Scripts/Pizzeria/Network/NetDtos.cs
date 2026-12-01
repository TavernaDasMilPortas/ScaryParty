using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using ScaryParty.Pizzeria.Domain.Models;
using ScaryParty.Pizzeria.Domain.Types;

namespace ScaryParty.Pizzeria.Network
{
    public struct NetPizzaSpecDto : INetworkSerializable, IEquatable<NetPizzaSpecDto>
    {
        public int BaseDoughId;
        public byte RequiredDoughStage;
        public int SauceId;
        public bool RequiresSauce;
        public byte SaucePortions;
        public byte ToppingCount;
        public int ToppingId_0;
        public byte ToppingStage_0;
        public byte ToppingQty_0;
        public int ToppingId_1;
        public byte ToppingStage_1;
        public byte ToppingQty_1;
        public int ToppingId_2;
        public byte ToppingStage_2;
        public byte ToppingQty_2;
        public int ToppingId_3;
        public byte ToppingStage_3;
        public byte ToppingQty_3;
        public int QuotedPrice;
        public int LegacyRecipeId;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref BaseDoughId);
            serializer.SerializeValue(ref RequiredDoughStage);
            serializer.SerializeValue(ref SauceId);
            serializer.SerializeValue(ref RequiresSauce);
            serializer.SerializeValue(ref SaucePortions);
            serializer.SerializeValue(ref ToppingCount);
            serializer.SerializeValue(ref ToppingId_0);
            serializer.SerializeValue(ref ToppingStage_0);
            serializer.SerializeValue(ref ToppingQty_0);
            serializer.SerializeValue(ref ToppingId_1);
            serializer.SerializeValue(ref ToppingStage_1);
            serializer.SerializeValue(ref ToppingQty_1);
            serializer.SerializeValue(ref ToppingId_2);
            serializer.SerializeValue(ref ToppingStage_2);
            serializer.SerializeValue(ref ToppingQty_2);
            serializer.SerializeValue(ref ToppingId_3);
            serializer.SerializeValue(ref ToppingStage_3);
            serializer.SerializeValue(ref ToppingQty_3);
            serializer.SerializeValue(ref QuotedPrice);
            serializer.SerializeValue(ref LegacyRecipeId);
        }

        public static NetPizzaSpecDto FromDomain(PizzaSpecification spec)
        {
            if (spec == null)
            {
                spec = PizzaSpecification.CreateDefaultCheese();
            }

            int count = spec.Toppings != null ? Math.Min(4, spec.Toppings.Count) : 0;
            var dto = new NetPizzaSpecDto
            {
                BaseDoughId = spec.BaseDoughId,
                RequiredDoughStage = (byte)spec.RequiredDoughStage,
                SauceId = spec.SauceId,
                RequiresSauce = spec.RequiresSauce,
                SaucePortions = (byte)Math.Clamp(spec.SaucePortions, 0, 255),
                ToppingCount = (byte)count,
                QuotedPrice = spec.QuotedPrice,
                LegacyRecipeId = spec.LegacyRecipeId
            };

            if (count > 0)
            {
                dto.ToppingId_0 = spec.Toppings[0].IngredientDefId;
                dto.ToppingStage_0 = (byte)spec.Toppings[0].RequiredStage;
                dto.ToppingQty_0 = (byte)Math.Clamp(spec.Toppings[0].PortionCount, 1, 255);
            }
            if (count > 1)
            {
                dto.ToppingId_1 = spec.Toppings[1].IngredientDefId;
                dto.ToppingStage_1 = (byte)spec.Toppings[1].RequiredStage;
                dto.ToppingQty_1 = (byte)Math.Clamp(spec.Toppings[1].PortionCount, 1, 255);
            }
            if (count > 2)
            {
                dto.ToppingId_2 = spec.Toppings[2].IngredientDefId;
                dto.ToppingStage_2 = (byte)spec.Toppings[2].RequiredStage;
                dto.ToppingQty_2 = (byte)Math.Clamp(spec.Toppings[2].PortionCount, 1, 255);
            }
            if (count > 3)
            {
                dto.ToppingId_3 = spec.Toppings[3].IngredientDefId;
                dto.ToppingStage_3 = (byte)spec.Toppings[3].RequiredStage;
                dto.ToppingQty_3 = (byte)Math.Clamp(spec.Toppings[3].PortionCount, 1, 255);
            }

            return dto;
        }

        public PizzaSpecification ToDomain()
        {
            var toppings = new List<ToppingRequirement>(ToppingCount);
            if (ToppingCount > 0 && ToppingId_0 > 0)
                toppings.Add(new ToppingRequirement(ToppingId_0, (ProcessingStage)ToppingStage_0, Math.Max(1, (int)ToppingQty_0)));
            if (ToppingCount > 1 && ToppingId_1 > 0)
                toppings.Add(new ToppingRequirement(ToppingId_1, (ProcessingStage)ToppingStage_1, Math.Max(1, (int)ToppingQty_1)));
            if (ToppingCount > 2 && ToppingId_2 > 0)
                toppings.Add(new ToppingRequirement(ToppingId_2, (ProcessingStage)ToppingStage_2, Math.Max(1, (int)ToppingQty_2)));
            if (ToppingCount > 3 && ToppingId_3 > 0)
                toppings.Add(new ToppingRequirement(ToppingId_3, (ProcessingStage)ToppingStage_3, Math.Max(1, (int)ToppingQty_3)));

            return new PizzaSpecification(
                BaseDoughId > 0 ? BaseDoughId : 2,
                SauceId > 0 ? SauceId : 3,
                RequiresSauce || BaseDoughId == 0,
                toppings,
                QuotedPrice > 0 ? QuotedPrice : 15,
                15f,
                (ProcessingStage)RequiredDoughStage,
                SaucePortions > 0 ? SaucePortions : 1,
                LegacyRecipeId);
        }

        public bool Equals(NetPizzaSpecDto other)
        {
            return BaseDoughId == other.BaseDoughId &&
                   RequiredDoughStage == other.RequiredDoughStage &&
                   SauceId == other.SauceId &&
                   RequiresSauce == other.RequiresSauce &&
                   SaucePortions == other.SaucePortions &&
                   ToppingCount == other.ToppingCount &&
                   ToppingId_0 == other.ToppingId_0 &&
                   ToppingStage_0 == other.ToppingStage_0 &&
                   ToppingQty_0 == other.ToppingQty_0 &&
                   ToppingId_1 == other.ToppingId_1 &&
                   ToppingStage_1 == other.ToppingStage_1 &&
                   ToppingQty_1 == other.ToppingQty_1 &&
                   ToppingId_2 == other.ToppingId_2 &&
                   ToppingStage_2 == other.ToppingStage_2 &&
                   ToppingQty_2 == other.ToppingQty_2 &&
                   ToppingId_3 == other.ToppingId_3 &&
                   ToppingStage_3 == other.ToppingStage_3 &&
                   ToppingQty_3 == other.ToppingQty_3 &&
                   QuotedPrice == other.QuotedPrice &&
                   LegacyRecipeId == other.LegacyRecipeId;
        }

        public override bool Equals(object obj) => obj is NetPizzaSpecDto other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(BaseDoughId, SauceId, ToppingCount, ToppingId_0, ToppingId_1, QuotedPrice);
    }

    [Serializable]
    public struct NetIngredientDto : INetworkSerializable, IEquatable<NetIngredientDto>
    {
        public int DefinitionId;
        public byte Stage;
        public byte Count;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref DefinitionId);
            serializer.SerializeValue(ref Stage);
            serializer.SerializeValue(ref Count);
        }

        public bool Equals(NetIngredientDto other)
            => DefinitionId == other.DefinitionId && Stage == other.Stage && Count == other.Count;

        public override bool Equals(object obj) => obj is NetIngredientDto other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(DefinitionId, Stage, Count);
        public override string ToString() => $"IngDef({DefinitionId}, Stage={Stage}, x{Count})";
    }

    public struct NetItemDto : INetworkSerializable, IEquatable<NetItemDto>
    {
        public const int MaxDistinctIngredients = 8;

        public ulong ItemId;
        public int DefinitionId;
        public int BaseDoughDefinitionId;
        public byte Category;
        public byte PrepStage;
        public byte CookingStage;
        public byte PackagingState;
        public byte LocationType;
        public ulong HolderId;
        public int SlotId;
        public float WorldX;
        public float WorldY;
        public float WorldZ;
        public float Quality;
        public float CookProgress;
        public float BurnProgress;
        public int LabelAddressId;
        public ulong ReservedByHold;
        public uint Revision;

        // Structured ingredients (up to 8 distinct entries with defId, stage and count)
        public byte DistinctIngredientCount;
        public NetIngredientDto Ing_0;
        public NetIngredientDto Ing_1;
        public NetIngredientDto Ing_2;
        public NetIngredientDto Ing_3;
        public NetIngredientDto Ing_4;
        public NetIngredientDto Ing_5;
        public NetIngredientDto Ing_6;
        public NetIngredientDto Ing_7;

        // Legacy compatibility fields
        public byte IngredientMask;
        public byte IngredientCount;
        public int IngredientId_0;
        public int IngredientId_1;
        public int IngredientId_2;
        public int IngredientId_3;

        public NetIngredientDto GetIngredient(int index)
        {
            switch (index)
            {
                case 0: return Ing_0;
                case 1: return Ing_1;
                case 2: return Ing_2;
                case 3: return Ing_3;
                case 4: return Ing_4;
                case 5: return Ing_5;
                case 6: return Ing_6;
                case 7: return Ing_7;
                default: return default;
            }
        }

        public void SetIngredient(int index, NetIngredientDto value)
        {
            switch (index)
            {
                case 0: Ing_0 = value; IngredientId_0 = value.DefinitionId; break;
                case 1: Ing_1 = value; IngredientId_1 = value.DefinitionId; break;
                case 2: Ing_2 = value; IngredientId_2 = value.DefinitionId; break;
                case 3: Ing_3 = value; IngredientId_3 = value.DefinitionId; break;
                case 4: Ing_4 = value; break;
                case 5: Ing_5 = value; break;
                case 6: Ing_6 = value; break;
                case 7: Ing_7 = value; break;
            }
        }

        public int LabelDestinationId
        {
            get => LabelAddressId;
            set => LabelAddressId = value;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ItemId);
            serializer.SerializeValue(ref DefinitionId);
            serializer.SerializeValue(ref BaseDoughDefinitionId);
            serializer.SerializeValue(ref Category);
            serializer.SerializeValue(ref PrepStage);
            serializer.SerializeValue(ref CookingStage);
            serializer.SerializeValue(ref PackagingState);
            serializer.SerializeValue(ref LocationType);
            serializer.SerializeValue(ref HolderId);
            serializer.SerializeValue(ref SlotId);
            serializer.SerializeValue(ref WorldX);
            serializer.SerializeValue(ref WorldY);
            serializer.SerializeValue(ref WorldZ);
            serializer.SerializeValue(ref Quality);
            serializer.SerializeValue(ref CookProgress);
            serializer.SerializeValue(ref BurnProgress);
            serializer.SerializeValue(ref LabelAddressId);
            serializer.SerializeValue(ref ReservedByHold);
            serializer.SerializeValue(ref Revision);

            serializer.SerializeValue(ref DistinctIngredientCount);
            Ing_0.NetworkSerialize(serializer);
            Ing_1.NetworkSerialize(serializer);
            Ing_2.NetworkSerialize(serializer);
            Ing_3.NetworkSerialize(serializer);
            Ing_4.NetworkSerialize(serializer);
            Ing_5.NetworkSerialize(serializer);
            Ing_6.NetworkSerialize(serializer);
            Ing_7.NetworkSerialize(serializer);

            serializer.SerializeValue(ref IngredientMask);
            serializer.SerializeValue(ref IngredientCount);
            serializer.SerializeValue(ref IngredientId_0);
            serializer.SerializeValue(ref IngredientId_1);
            serializer.SerializeValue(ref IngredientId_2);
            serializer.SerializeValue(ref IngredientId_3);
        }

        public bool Equals(NetItemDto other)
            => ItemId == other.ItemId &&
               BaseDoughDefinitionId == other.BaseDoughDefinitionId &&
               LocationType == other.LocationType &&
               HolderId == other.HolderId &&
               SlotId == other.SlotId &&
               Math.Abs(WorldX - other.WorldX) < 0.01f &&
               Math.Abs(WorldY - other.WorldY) < 0.01f &&
               Math.Abs(WorldZ - other.WorldZ) < 0.01f &&
               CookingStage == other.CookingStage &&
               PackagingState == other.PackagingState &&
               LabelAddressId == other.LabelAddressId &&
               ReservedByHold == other.ReservedByHold &&
               DistinctIngredientCount == other.DistinctIngredientCount &&
               Ing_0.Equals(other.Ing_0) &&
               Ing_1.Equals(other.Ing_1) &&
               Ing_2.Equals(other.Ing_2) &&
               Ing_3.Equals(other.Ing_3) &&
               Ing_4.Equals(other.Ing_4) &&
               Ing_5.Equals(other.Ing_5) &&
               Ing_6.Equals(other.Ing_6) &&
               Ing_7.Equals(other.Ing_7) &&
               IngredientMask == other.IngredientMask &&
               IngredientCount == other.IngredientCount &&
               IngredientId_0 == other.IngredientId_0 &&
               IngredientId_1 == other.IngredientId_1 &&
               IngredientId_2 == other.IngredientId_2 &&
               IngredientId_3 == other.IngredientId_3 &&
               Math.Abs(CookProgress - other.CookProgress) < 0.04f &&
               Math.Abs(BurnProgress - other.BurnProgress) < 0.04f;

        public override bool Equals(object obj) => obj is NetItemDto other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(ItemId, Revision, LocationType, HolderId, SlotId, CookingStage);
    }

    public struct NetToolDto : INetworkSerializable, IEquatable<NetToolDto>
    {
        public ulong ToolId;
        public int DefinitionId;
        public byte Capabilities;
        public byte LocationType;
        public ulong HolderId;
        public int SlotId;
        public ulong WorkerId;
        public double LeaseExpiration;
        public uint Revision;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ToolId);
            serializer.SerializeValue(ref DefinitionId);
            serializer.SerializeValue(ref Capabilities);
            serializer.SerializeValue(ref LocationType);
            serializer.SerializeValue(ref HolderId);
            serializer.SerializeValue(ref SlotId);
            serializer.SerializeValue(ref WorkerId);
            serializer.SerializeValue(ref LeaseExpiration);
            serializer.SerializeValue(ref Revision);
        }

        public bool Equals(NetToolDto other)
            => ToolId == other.ToolId && Revision == other.Revision && WorkerId == other.WorkerId && LocationType == other.LocationType && HolderId == other.HolderId && SlotId == other.SlotId;

        public override bool Equals(object obj) => obj is NetToolDto other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(ToolId, Revision);
    }

    public struct NetStorageDto : INetworkSerializable, IEquatable<NetStorageDto>
    {
        public int StorageId;
        public int IngredientDefId;
        public int Quantity;
        public int MaxCapacity;
        public uint Revision;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref StorageId);
            serializer.SerializeValue(ref IngredientDefId);
            serializer.SerializeValue(ref Quantity);
            serializer.SerializeValue(ref MaxCapacity);
            serializer.SerializeValue(ref Revision);
        }

        public bool Equals(NetStorageDto other)
            => StorageId == other.StorageId && IngredientDefId == other.IngredientDefId && Quantity == other.Quantity && Revision == other.Revision;

        public override bool Equals(object obj) => obj is NetStorageDto other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(StorageId, IngredientDefId, Quantity);
    }

    public struct NetStationSlotDto : INetworkSerializable, IEquatable<NetStationSlotDto>
    {
        public int StationId;
        public int SlotIndex;
        public ulong HeldItemId;
        public ulong SecondaryItemId;
        public byte Kind;
        public ulong ToolItemId;
        public ulong WorkerId;
        public ulong InitiatorClientId;
        public byte Phase;
        public float Accumulated;
        public float Duration;
        public double ServerTime;
        public int ProcessId;
        public uint Revision;

        public float Progress => Duration > 0 ? Math.Clamp(Accumulated / Duration, 0f, 1f) : 0f;
        public float CapturedDuration => Duration;
        public double OperationStartTime => ServerTime;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref StationId);
            serializer.SerializeValue(ref SlotIndex);
            serializer.SerializeValue(ref HeldItemId);
            serializer.SerializeValue(ref SecondaryItemId);
            serializer.SerializeValue(ref Kind);
            serializer.SerializeValue(ref ToolItemId);
            serializer.SerializeValue(ref WorkerId);
            serializer.SerializeValue(ref InitiatorClientId);
            serializer.SerializeValue(ref Phase);
            serializer.SerializeValue(ref Accumulated);
            serializer.SerializeValue(ref Duration);
            serializer.SerializeValue(ref ServerTime);
            serializer.SerializeValue(ref ProcessId);
            serializer.SerializeValue(ref Revision);
        }

        public bool Equals(NetStationSlotDto other)
            => StationId == other.StationId && SlotIndex == other.SlotIndex && HeldItemId == other.HeldItemId && SecondaryItemId == other.SecondaryItemId && Kind == other.Kind && WorkerId == other.WorkerId && InitiatorClientId == other.InitiatorClientId && Phase == other.Phase && Revision == other.Revision && Math.Abs(Accumulated - other.Accumulated) < 0.15f;

        public override bool Equals(object obj) => obj is NetStationSlotDto other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(StationId, SlotIndex, Revision);
    }

    public struct NetOrderDto : INetworkSerializable, IEquatable<NetOrderDto>
    {
        public ulong OrderId;
        public byte SourceType;
        public int DestinationId;
        public int TableId;
        public ulong CustomerId;
        public byte Lifecycle;
        public double DeadlineTime;
        public int QuotedReward;
        public int FinalEarnedReward;
        public bool TicketArchived;
        public ulong ClaimedByClientId;
        public byte TaskStage;
        public int LineCount;
        public uint Revision;

        public NetPizzaSpecDto Spec_0;
        public int RecipeId_0;
        public int Qty_0;
        public NetPizzaSpecDto Spec_1;
        public int RecipeId_1;
        public int Qty_1;
        public NetPizzaSpecDto Spec_2;
        public int RecipeId_2;
        public int Qty_2;

        public bool IsDineIn => SourceType == (byte)OrderSourceType.WalkIn || TableId >= 0 || CustomerId > 0 || DestinationId >= 1000;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref OrderId);
            serializer.SerializeValue(ref SourceType);
            serializer.SerializeValue(ref DestinationId);
            serializer.SerializeValue(ref TableId);
            serializer.SerializeValue(ref CustomerId);
            serializer.SerializeValue(ref Lifecycle);
            serializer.SerializeValue(ref DeadlineTime);
            serializer.SerializeValue(ref QuotedReward);
            serializer.SerializeValue(ref FinalEarnedReward);
            serializer.SerializeValue(ref TicketArchived);
            serializer.SerializeValue(ref ClaimedByClientId);
            serializer.SerializeValue(ref TaskStage);
            serializer.SerializeValue(ref LineCount);

            Spec_0.NetworkSerialize(serializer);
            serializer.SerializeValue(ref RecipeId_0);
            serializer.SerializeValue(ref Qty_0);
            Spec_1.NetworkSerialize(serializer);
            serializer.SerializeValue(ref RecipeId_1);
            serializer.SerializeValue(ref Qty_1);
            Spec_2.NetworkSerialize(serializer);
            serializer.SerializeValue(ref RecipeId_2);
            serializer.SerializeValue(ref Qty_2);

            serializer.SerializeValue(ref Revision);
        }

        public bool Equals(NetOrderDto other)
            => OrderId == other.OrderId &&
               SourceType == other.SourceType &&
               DestinationId == other.DestinationId &&
               TableId == other.TableId &&
               CustomerId == other.CustomerId &&
               Lifecycle == other.Lifecycle &&
               TicketArchived == other.TicketArchived &&
               ClaimedByClientId == other.ClaimedByClientId &&
               TaskStage == other.TaskStage &&
               Spec_0.Equals(other.Spec_0) &&
               Spec_1.Equals(other.Spec_1) &&
               Spec_2.Equals(other.Spec_2) &&
               Revision == other.Revision;

        public override bool Equals(object obj) => obj is NetOrderDto other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(OrderId, Lifecycle, TicketArchived, ClaimedByClientId, TaskStage, Revision);
    }

    public struct NetOrderLineDto : INetworkSerializable, IEquatable<NetOrderLineDto>
    {
        public ulong OrderLineId;
        public ulong OrderId;
        public int RecipeId;
        public NetPizzaSpecDto Spec;
        public int RequestedQuantity;
        public int DeliveredQuantity;
        public uint Revision;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref OrderLineId);
            serializer.SerializeValue(ref OrderId);
            serializer.SerializeValue(ref RecipeId);
            Spec.NetworkSerialize(serializer);
            serializer.SerializeValue(ref RequestedQuantity);
            serializer.SerializeValue(ref DeliveredQuantity);
            serializer.SerializeValue(ref Revision);
        }

        public bool Equals(NetOrderLineDto other)
            => OrderLineId == other.OrderLineId &&
               RequestedQuantity == other.RequestedQuantity &&
               DeliveredQuantity == other.DeliveredQuantity &&
               Spec.Equals(other.Spec) &&
               Revision == other.Revision;

        public override bool Equals(object obj) => obj is NetOrderLineDto other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(OrderLineId, Revision);
    }

    public struct NetCallDto : INetworkSerializable, IEquatable<NetCallDto>
    {
        public ulong CallId;
        public int AddressId;
        public float ExpiresAt;
        public NetPizzaSpecDto PrimarySpec;
        public int PrimaryQty;
        public uint Revision;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref CallId);
            serializer.SerializeValue(ref AddressId);
            serializer.SerializeValue(ref ExpiresAt);
            PrimarySpec.NetworkSerialize(serializer);
            serializer.SerializeValue(ref PrimaryQty);
            serializer.SerializeValue(ref Revision);
        }

        public bool Equals(NetCallDto other)
            => CallId == other.CallId && PrimarySpec.Equals(other.PrimarySpec) && Revision == other.Revision;

        public override bool Equals(object obj) => obj is NetCallDto other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(CallId, Revision);
    }

    public struct NetStackDto : INetworkSerializable, IEquatable<NetStackDto>
    {
        public ulong StackId;
        public int StationId;
        public int Capacity;
        public int ItemCount;
        public ulong TopItemId;
        public uint Revision;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref StackId);
            serializer.SerializeValue(ref StationId);
            serializer.SerializeValue(ref Capacity);
            serializer.SerializeValue(ref ItemCount);
            serializer.SerializeValue(ref TopItemId);
            serializer.SerializeValue(ref Revision);
        }

        public bool Equals(NetStackDto other)
            => StackId == other.StackId && ItemCount == other.ItemCount && TopItemId == other.TopItemId && Revision == other.Revision;

        public override bool Equals(object obj) => obj is NetStackDto other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(StackId, Revision);
    }

    public struct NetBackpackDto : INetworkSerializable, IEquatable<NetBackpackDto>
    {
        public ulong BackpackId;
        public ulong EquippedBy;
        public float PosX, PosY, PosZ;
        public float RotX, RotY, RotZ, RotW;
        public int Capacity;
        public int EffectiveCapacity;
        public int ItemCount;
        public int Integrity;
        public int MaxIntegrity;
        public bool IsTorn;
        public uint Revision;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref BackpackId);
            serializer.SerializeValue(ref EquippedBy);
            serializer.SerializeValue(ref PosX);
            serializer.SerializeValue(ref PosY);
            serializer.SerializeValue(ref PosZ);
            serializer.SerializeValue(ref RotX);
            serializer.SerializeValue(ref RotY);
            serializer.SerializeValue(ref RotZ);
            serializer.SerializeValue(ref RotW);
            serializer.SerializeValue(ref Capacity);
            serializer.SerializeValue(ref EffectiveCapacity);
            serializer.SerializeValue(ref ItemCount);
            serializer.SerializeValue(ref Integrity);
            serializer.SerializeValue(ref MaxIntegrity);
            serializer.SerializeValue(ref IsTorn);
            serializer.SerializeValue(ref Revision);
        }

        public bool Equals(NetBackpackDto other)
            => BackpackId == other.BackpackId &&
               EquippedBy == other.EquippedBy &&
               Capacity == other.Capacity &&
               EffectiveCapacity == other.EffectiveCapacity &&
               ItemCount == other.ItemCount &&
               Integrity == other.Integrity &&
               MaxIntegrity == other.MaxIntegrity &&
               IsTorn == other.IsTorn &&
               Revision == other.Revision;

        public override bool Equals(object obj) => obj is NetBackpackDto other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(BackpackId, Integrity, IsTorn, Revision);
    }

    public struct NetSupplyDto : INetworkSerializable, IEquatable<NetSupplyDto>
    {
        public ulong SupplyOrderId;
        public byte State;
        public double OrderedTime;
        public double ExpectedArrivalTime;
        public int TotalCost;
        public int ReceivingSlotIndex;
        public int PrimaryIngredientDefId;
        public int TotalOrderedUnits;
        public Unity.Collections.FixedString64Bytes Summary;
        public uint Revision;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref SupplyOrderId);
            serializer.SerializeValue(ref State);
            serializer.SerializeValue(ref OrderedTime);
            serializer.SerializeValue(ref ExpectedArrivalTime);
            serializer.SerializeValue(ref TotalCost);
            serializer.SerializeValue(ref ReceivingSlotIndex);
            serializer.SerializeValue(ref PrimaryIngredientDefId);
            serializer.SerializeValue(ref TotalOrderedUnits);
            serializer.SerializeValue(ref Summary);
            serializer.SerializeValue(ref Revision);
        }

        public bool Equals(NetSupplyDto other)
            => SupplyOrderId == other.SupplyOrderId &&
               State == other.State &&
               Math.Abs(OrderedTime - other.OrderedTime) < 0.05 &&
               Math.Abs(ExpectedArrivalTime - other.ExpectedArrivalTime) < 0.05 &&
               TotalCost == other.TotalCost &&
               ReceivingSlotIndex == other.ReceivingSlotIndex &&
               PrimaryIngredientDefId == other.PrimaryIngredientDefId &&
               TotalOrderedUnits == other.TotalOrderedUnits &&
               Summary.Equals(other.Summary) &&
               Revision == other.Revision;

        public override bool Equals(object obj) => obj is NetSupplyDto other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(SupplyOrderId, State, PrimaryIngredientDefId, TotalOrderedUnits, Revision);
    }

    public struct NetUpgradeDto : INetworkSerializable, IEquatable<NetUpgradeDto>
    {
        public int UpgradeId;
        public int Level;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref UpgradeId);
            serializer.SerializeValue(ref Level);
        }

        public bool Equals(NetUpgradeDto other)
            => UpgradeId == other.UpgradeId && Level == other.Level;

        public override bool Equals(object obj) => obj is NetUpgradeDto other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(UpgradeId, Level);
    }

    public struct NetCustomerDto : INetworkSerializable, IEquatable<NetCustomerDto>
    {
        public ulong CustomerId;
        public byte Phase;
        public int QueueIndex;
        public int QueueSlotIndex;
        public int AssignedTableId;
        public ulong OrderId;
        public NetPizzaSpecDto RequestedSpec;
        public int PositiveTraitId;
        public int NegativeTraitId;
        public int VisualColorIndex;
        public float QueuePatienceMax;
        public float QueuePatienceRemaining;
        public float FoodPatienceMax;
        public float FoodPatienceRemaining;
        public ulong AttendedByPlayerId;
        public float AttendProgressNormalized;
        public bool IsMonsterCustomer;
        public uint Revision;

        public bool IsInQueue => Phase == (byte)CustomerPhase.EnteringQueue ||
                                 Phase == (byte)CustomerPhase.WaitingInQueue ||
                                 Phase == (byte)CustomerPhase.BeingAttended;

        public bool IsWaitingForFood => Phase == (byte)CustomerPhase.WalkingToTable ||
                                        Phase == (byte)CustomerPhase.SeatedWaitingFood;

        public float ActivePatienceNormalized
        {
            get
            {
                if (IsInQueue)
                    return QueuePatienceMax > 0.01f ? Math.Clamp(QueuePatienceRemaining / QueuePatienceMax, 0f, 1f) : 1f;
                if (IsWaitingForFood)
                    return FoodPatienceMax > 0.01f ? Math.Clamp(FoodPatienceRemaining / FoodPatienceMax, 0f, 1f) : 1f;
                return 1f;
            }
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref CustomerId);
            serializer.SerializeValue(ref Phase);
            serializer.SerializeValue(ref QueueIndex);
            serializer.SerializeValue(ref QueueSlotIndex);
            serializer.SerializeValue(ref AssignedTableId);
            serializer.SerializeValue(ref OrderId);
            RequestedSpec.NetworkSerialize(serializer);
            serializer.SerializeValue(ref PositiveTraitId);
            serializer.SerializeValue(ref NegativeTraitId);
            serializer.SerializeValue(ref VisualColorIndex);
            serializer.SerializeValue(ref QueuePatienceMax);
            serializer.SerializeValue(ref QueuePatienceRemaining);
            serializer.SerializeValue(ref FoodPatienceMax);
            serializer.SerializeValue(ref FoodPatienceRemaining);
            serializer.SerializeValue(ref AttendedByPlayerId);
            serializer.SerializeValue(ref AttendProgressNormalized);
            serializer.SerializeValue(ref IsMonsterCustomer);
            serializer.SerializeValue(ref Revision);
        }

        public bool Equals(NetCustomerDto other)
            => CustomerId == other.CustomerId &&
               Phase == other.Phase &&
               QueueIndex == other.QueueIndex &&
               QueueSlotIndex == other.QueueSlotIndex &&
               AssignedTableId == other.AssignedTableId &&
               OrderId == other.OrderId &&
               PositiveTraitId == other.PositiveTraitId &&
               NegativeTraitId == other.NegativeTraitId &&
               AttendedByPlayerId == other.AttendedByPlayerId &&
               IsMonsterCustomer == other.IsMonsterCustomer &&
               Math.Abs(AttendProgressNormalized - other.AttendProgressNormalized) < 0.01f &&
               Math.Abs(QueuePatienceRemaining - other.QueuePatienceRemaining) < 1.0f &&
               Math.Abs(FoodPatienceRemaining - other.FoodPatienceRemaining) < 1.0f &&
               Revision == other.Revision;

        public override bool Equals(object obj) => obj is NetCustomerDto other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(CustomerId, Phase, QueueIndex, AssignedTableId, Revision);
    }

    public struct NetTableDto : INetworkSerializable, IEquatable<NetTableDto>
    {
        public int TableId;
        public ulong ReservedByCustomerId;
        public ulong ActiveOrderId;
        public ulong ServedPizzaItemId;
        public uint Revision;

        public bool IsFree => ReservedByCustomerId == 0;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref TableId);
            serializer.SerializeValue(ref ReservedByCustomerId);
            serializer.SerializeValue(ref ActiveOrderId);
            serializer.SerializeValue(ref ServedPizzaItemId);
            serializer.SerializeValue(ref Revision);
        }

        public bool Equals(NetTableDto other)
            => TableId == other.TableId &&
               ReservedByCustomerId == other.ReservedByCustomerId &&
               ActiveOrderId == other.ActiveOrderId &&
               ServedPizzaItemId == other.ServedPizzaItemId &&
               Revision == other.Revision;

        public override bool Equals(object obj) => obj is NetTableDto other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(TableId, ReservedByCustomerId, ServedPizzaItemId, Revision);
    }

    public static class LocationRefSerializationExtensions
    {
        public static void WriteValueSafe(this FastBufferWriter writer, in LocationRef location)
        {
            writer.WriteValueSafe((byte)location.Type);
            writer.WriteValueSafe(location.HolderId);
            writer.WriteValueSafe(location.SlotId);
            writer.WriteValueSafe(location.WorldX);
            writer.WriteValueSafe(location.WorldY);
            writer.WriteValueSafe(location.WorldZ);
        }

        public static void ReadValueSafe(this FastBufferReader reader, out LocationRef location)
        {
            reader.ReadValueSafe(out byte type);
            reader.ReadValueSafe(out ulong holderId);
            reader.ReadValueSafe(out int slotId);
            reader.ReadValueSafe(out float x);
            reader.ReadValueSafe(out float y);
            reader.ReadValueSafe(out float z);
            location = new LocationRef((LocationType)type, holderId, slotId, x, y, z);
        }
    }

    public struct NetNightStateDto : INetworkSerializable, IEquatable<NetNightStateDto>
    {
        public int NightNumber;
        public int TargetNightNumber;
        public byte Phase;
        public byte DefeatReason;
        public float RemainingSeconds;
        public float ElapsedSeconds;
        public float PrepRemainingSeconds;
        public float GraceRemainingSeconds;
        public bool UnlimitedShiftTime;
        public bool IsShiftClockPaused;
        public float ShiftClockSpeedMultiplier;
        public bool IsForcedDebugOutcome;
        public int EarnedRevenue;
        public int RevenueGoal;
        public int LastCompletedNightRevenueGoal;
        public int OrdersCompleted;
        public int OrdersFailed;
        public int LostCustomers;
        public int Reputation;
        public int LastReputationDelta;
        public Unity.Collections.FixedString64Bytes LastReputationReason;
        public int FrozenHumanCount;
        public int BaseGoal;
        public float HumanScaleFactor;
        public float ModifierMultiplier;
        public byte GoalSource;
        public int NightSupplySpent;
        public int NightShopSpent;
        public int NightWagesSpent;
        public uint Revision;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref NightNumber);
            serializer.SerializeValue(ref TargetNightNumber);
            serializer.SerializeValue(ref Phase);
            serializer.SerializeValue(ref DefeatReason);
            serializer.SerializeValue(ref RemainingSeconds);
            serializer.SerializeValue(ref ElapsedSeconds);
            serializer.SerializeValue(ref PrepRemainingSeconds);
            serializer.SerializeValue(ref GraceRemainingSeconds);
            serializer.SerializeValue(ref UnlimitedShiftTime);
            serializer.SerializeValue(ref IsShiftClockPaused);
            serializer.SerializeValue(ref ShiftClockSpeedMultiplier);
            serializer.SerializeValue(ref IsForcedDebugOutcome);
            serializer.SerializeValue(ref EarnedRevenue);
            serializer.SerializeValue(ref RevenueGoal);
            serializer.SerializeValue(ref LastCompletedNightRevenueGoal);
            serializer.SerializeValue(ref OrdersCompleted);
            serializer.SerializeValue(ref OrdersFailed);
            serializer.SerializeValue(ref LostCustomers);
            serializer.SerializeValue(ref Reputation);
            serializer.SerializeValue(ref LastReputationDelta);
            serializer.SerializeValue(ref LastReputationReason);
            serializer.SerializeValue(ref FrozenHumanCount);
            serializer.SerializeValue(ref BaseGoal);
            serializer.SerializeValue(ref HumanScaleFactor);
            serializer.SerializeValue(ref ModifierMultiplier);
            serializer.SerializeValue(ref GoalSource);
            serializer.SerializeValue(ref NightSupplySpent);
            serializer.SerializeValue(ref NightShopSpent);
            serializer.SerializeValue(ref NightWagesSpent);
            serializer.SerializeValue(ref Revision);
        }

        public bool Equals(NetNightStateDto other)
            => NightNumber == other.NightNumber &&
               TargetNightNumber == other.TargetNightNumber &&
               Phase == other.Phase &&
               DefeatReason == other.DefeatReason &&
               UnlimitedShiftTime == other.UnlimitedShiftTime &&
               IsShiftClockPaused == other.IsShiftClockPaused &&
               IsForcedDebugOutcome == other.IsForcedDebugOutcome &&
               Math.Abs(ShiftClockSpeedMultiplier - other.ShiftClockSpeedMultiplier) < 0.01f &&
               Math.Abs(ElapsedSeconds - other.ElapsedSeconds) < 0.9f &&
               EarnedRevenue == other.EarnedRevenue &&
               RevenueGoal == other.RevenueGoal &&
               LastCompletedNightRevenueGoal == other.LastCompletedNightRevenueGoal &&
               OrdersCompleted == other.OrdersCompleted &&
               OrdersFailed == other.OrdersFailed &&
               LostCustomers == other.LostCustomers &&
               Reputation == other.Reputation &&
               LastReputationDelta == other.LastReputationDelta &&
               LastReputationReason.Equals(other.LastReputationReason) &&
               FrozenHumanCount == other.FrozenHumanCount &&
               BaseGoal == other.BaseGoal &&
               GoalSource == other.GoalSource &&
               NightSupplySpent == other.NightSupplySpent &&
               NightShopSpent == other.NightShopSpent &&
               NightWagesSpent == other.NightWagesSpent &&
               Math.Abs(RemainingSeconds - other.RemainingSeconds) < 0.9f &&
               Math.Abs(PrepRemainingSeconds - other.PrepRemainingSeconds) < 0.9f &&
               Math.Abs(GraceRemainingSeconds - other.GraceRemainingSeconds) < 0.9f;

        public override bool Equals(object obj) => obj is NetNightStateDto other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(NightNumber, Phase, EarnedRevenue, RevenueGoal, Reputation, OrdersCompleted, Revision);
    }

    public struct NetWeaponStateDto : INetworkSerializable, IEquatable<NetWeaponStateDto>
    {
        public uint WeaponId;
        public byte WeaponType;
        public bool IsAvailableOnRack;
        public bool IsSlinged;
        public ulong OwnerClientId;
        public int CurrentMagAmmo;
        public int MaxMagAmmo;
        public int RackReserveAmmo;
        public double ReloadEndsAt;
        public uint Revision;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref WeaponId);
            serializer.SerializeValue(ref WeaponType);
            serializer.SerializeValue(ref IsAvailableOnRack);
            serializer.SerializeValue(ref IsSlinged);
            serializer.SerializeValue(ref OwnerClientId);
            serializer.SerializeValue(ref CurrentMagAmmo);
            serializer.SerializeValue(ref MaxMagAmmo);
            serializer.SerializeValue(ref RackReserveAmmo);
            serializer.SerializeValue(ref ReloadEndsAt);
            serializer.SerializeValue(ref Revision);
        }

        public bool Equals(NetWeaponStateDto other)
            => WeaponId == other.WeaponId &&
               WeaponType == other.WeaponType &&
               IsAvailableOnRack == other.IsAvailableOnRack &&
               IsSlinged == other.IsSlinged &&
               OwnerClientId == other.OwnerClientId &&
               CurrentMagAmmo == other.CurrentMagAmmo &&
               RackReserveAmmo == other.RackReserveAmmo &&
               MaxMagAmmo == other.MaxMagAmmo && ReloadEndsAt == other.ReloadEndsAt &&
               Revision == other.Revision;

        public override bool Equals(object obj) => obj is NetWeaponStateDto other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(WeaponId, WeaponType, IsSlinged, OwnerClientId, CurrentMagAmmo, RackReserveAmmo, Revision);
    }

    public struct NetPlayerCombatDto : INetworkSerializable, IEquatable<NetPlayerCombatDto>
    {
        public ulong ClientId;
        public int CurrentHp;
        public int MaxHp;
        public bool IsIncapacitated;
        public bool IsDead;
        public float RescueRemainingSeconds;
        public float RescueProgress;
        public ulong RescuedByClientId;
        public byte RescueMode; // 0 = None, 1 = HealWounded, 2 = ReviveIncapacitated
        public ulong SpectatingTargetClientId;
        public bool IsAiming;
        public uint Revision;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref CurrentHp);
            serializer.SerializeValue(ref MaxHp);
            serializer.SerializeValue(ref IsIncapacitated);
            serializer.SerializeValue(ref IsDead);
            serializer.SerializeValue(ref RescueRemainingSeconds);
            serializer.SerializeValue(ref RescueProgress);
            serializer.SerializeValue(ref RescuedByClientId);
            serializer.SerializeValue(ref RescueMode);
            serializer.SerializeValue(ref SpectatingTargetClientId);
            serializer.SerializeValue(ref IsAiming);
            serializer.SerializeValue(ref Revision);
        }

        public bool Equals(NetPlayerCombatDto other)
            => ClientId == other.ClientId &&
               CurrentHp == other.CurrentHp &&
               MaxHp == other.MaxHp &&
               IsIncapacitated == other.IsIncapacitated &&
               IsDead == other.IsDead &&
               Math.Abs(RescueRemainingSeconds - other.RescueRemainingSeconds) < 0.1f &&
               Math.Abs(RescueProgress - other.RescueProgress) < 0.02f &&
               RescuedByClientId == other.RescuedByClientId &&
               RescueMode == other.RescueMode &&
               SpectatingTargetClientId == other.SpectatingTargetClientId &&
               IsAiming == other.IsAiming &&
               Revision == other.Revision;

        public override bool Equals(object obj) => obj is NetPlayerCombatDto other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(ClientId, CurrentHp, IsIncapacitated, IsDead, RescueMode, RescuedByClientId, IsAiming, Revision);
    }

    public struct NetMotorcycleDto : INetworkSerializable, IEquatable<NetMotorcycleDto>
    {
        public bool IsActive;
        public bool IsMounted;
        public ulong RiderClientId;
        public float PosX;
        public float PosY;
        public float PosZ;
        public float RotX;
        public float RotY;
        public float RotZ;
        public float RotW;
        public float Speed;
        public uint HornCounter;
        public uint Revision;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref IsActive);
            serializer.SerializeValue(ref IsMounted);
            serializer.SerializeValue(ref RiderClientId);
            serializer.SerializeValue(ref PosX);
            serializer.SerializeValue(ref PosY);
            serializer.SerializeValue(ref PosZ);
            serializer.SerializeValue(ref RotX);
            serializer.SerializeValue(ref RotY);
            serializer.SerializeValue(ref RotZ);
            serializer.SerializeValue(ref RotW);
            serializer.SerializeValue(ref Speed);
            serializer.SerializeValue(ref HornCounter);
            serializer.SerializeValue(ref Revision);
        }

        public bool Equals(NetMotorcycleDto other)
            => IsActive == other.IsActive &&
               IsMounted == other.IsMounted &&
               RiderClientId == other.RiderClientId &&
               Math.Abs(PosX - other.PosX) < 0.01f &&
               Math.Abs(PosY - other.PosY) < 0.01f &&
               Math.Abs(PosZ - other.PosZ) < 0.01f &&
               HornCounter == other.HornCounter &&
               Revision == other.Revision;

        public override bool Equals(object obj) => obj is NetMotorcycleDto other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(IsActive, IsMounted, RiderClientId, HornCounter, Revision);
    }

    public struct NetRunStateDto : INetworkSerializable, IEquatable<NetRunStateDto>
    {
        public int CurrentRunNight;
        public int TargetNightNumber;
        public int MaxRunNights;
        public bool IsRunCompleted;
        public bool IsRunVictory;
        public bool IsPreparationOpen;
        public bool IsVoteResolved;
        public Unity.Collections.FixedString32Bytes OptionAId;
        public Unity.Collections.FixedString64Bytes OptionATitle;
        public Unity.Collections.FixedString128Bytes OptionADesc;
        public int OptionAVotes;
        public Unity.Collections.FixedString32Bytes OptionBId;
        public Unity.Collections.FixedString64Bytes OptionBTitle;
        public Unity.Collections.FixedString128Bytes OptionBDesc;
        public int OptionBVotes;
        public Unity.Collections.FixedString64Bytes WinningOptionTitle;
        public int ReadyCount;
        public int TotalHumans;
        public bool HasOvenTimer;
        public int ExtraBackpackCapacity;
        public float EmployeeErrorMultiplier;
        public float VampireSpawnMultiplier;
        public float DemandMultiplier;
        public float SupplyEtaMultiplier;
        public Unity.Collections.FixedString32Bytes ActivePresetId;
        public bool AllowDebugPanel;
        public bool IsDebugTaintedRun;
        public byte IntermissionStage;
        public double RevealStartedAtServerTime;
        public double CountdownStartsAtServerTime;
        public double StartNightAtServerTime;
        public Unity.Collections.FixedString64Bytes WinningHindranceId;
        public Unity.Collections.FixedString64Bytes WinningOpportunityId;
        public uint Revision;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref CurrentRunNight);
            serializer.SerializeValue(ref TargetNightNumber);
            serializer.SerializeValue(ref MaxRunNights);
            serializer.SerializeValue(ref IsRunCompleted);
            serializer.SerializeValue(ref IsRunVictory);
            serializer.SerializeValue(ref IsPreparationOpen);
            serializer.SerializeValue(ref IsVoteResolved);
            serializer.SerializeValue(ref OptionAId);
            serializer.SerializeValue(ref OptionATitle);
            serializer.SerializeValue(ref OptionADesc);
            serializer.SerializeValue(ref OptionAVotes);
            serializer.SerializeValue(ref OptionBId);
            serializer.SerializeValue(ref OptionBTitle);
            serializer.SerializeValue(ref OptionBDesc);
            serializer.SerializeValue(ref OptionBVotes);
            serializer.SerializeValue(ref WinningOptionTitle);
            serializer.SerializeValue(ref ReadyCount);
            serializer.SerializeValue(ref TotalHumans);
            serializer.SerializeValue(ref HasOvenTimer);
            serializer.SerializeValue(ref ExtraBackpackCapacity);
            serializer.SerializeValue(ref EmployeeErrorMultiplier);
            serializer.SerializeValue(ref VampireSpawnMultiplier);
            serializer.SerializeValue(ref DemandMultiplier);
            serializer.SerializeValue(ref SupplyEtaMultiplier);
            serializer.SerializeValue(ref ActivePresetId);
            serializer.SerializeValue(ref AllowDebugPanel);
            serializer.SerializeValue(ref IsDebugTaintedRun);
            serializer.SerializeValue(ref IntermissionStage);
            serializer.SerializeValue(ref RevealStartedAtServerTime);
            serializer.SerializeValue(ref CountdownStartsAtServerTime);
            serializer.SerializeValue(ref StartNightAtServerTime);
            serializer.SerializeValue(ref WinningHindranceId);
            serializer.SerializeValue(ref WinningOpportunityId);
            serializer.SerializeValue(ref Revision);
        }

        public bool Equals(NetRunStateDto other)
            => CurrentRunNight == other.CurrentRunNight &&
               TargetNightNumber == other.TargetNightNumber &&
               MaxRunNights == other.MaxRunNights &&
               IsRunCompleted == other.IsRunCompleted &&
               IsRunVictory == other.IsRunVictory &&
               IsPreparationOpen == other.IsPreparationOpen &&
               IsVoteResolved == other.IsVoteResolved &&
               OptionAId.Equals(other.OptionAId) &&
               OptionAVotes == other.OptionAVotes &&
               OptionBId.Equals(other.OptionBId) &&
               OptionBVotes == other.OptionBVotes &&
               WinningOptionTitle.Equals(other.WinningOptionTitle) &&
               ReadyCount == other.ReadyCount &&
               TotalHumans == other.TotalHumans &&
               HasOvenTimer == other.HasOvenTimer &&
               ExtraBackpackCapacity == other.ExtraBackpackCapacity &&
               ActivePresetId.Equals(other.ActivePresetId) &&
               AllowDebugPanel == other.AllowDebugPanel &&
               IsDebugTaintedRun == other.IsDebugTaintedRun &&
               IntermissionStage == other.IntermissionStage &&
               Math.Abs(RevealStartedAtServerTime - other.RevealStartedAtServerTime) < 0.001 &&
               Math.Abs(CountdownStartsAtServerTime - other.CountdownStartsAtServerTime) < 0.001 &&
               Math.Abs(StartNightAtServerTime - other.StartNightAtServerTime) < 0.001 &&
               WinningHindranceId.Equals(other.WinningHindranceId) &&
               WinningOpportunityId.Equals(other.WinningOpportunityId) &&
               Math.Abs(EmployeeErrorMultiplier - other.EmployeeErrorMultiplier) < 0.01f &&
               Math.Abs(SupplyEtaMultiplier - other.SupplyEtaMultiplier) < 0.01f &&
               Revision == other.Revision;

        public override bool Equals(object obj) => obj is NetRunStateDto other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(CurrentRunNight, IsRunCompleted, IsRunVictory, IsPreparationOpen, ReadyCount, Revision);
    }

    public struct NetMonsterDto : INetworkSerializable, IEquatable<NetMonsterDto>
    {
        public ulong MonsterId;
        public byte Species;
        public byte BehaviorState;
        public byte TelegraphKind; // 0=None, 1=RoofDrop, 2=WerewolfLunge, 3=GhostBlink, 4=SeatedCustomer
        public uint AnimationSequence;
        public byte AnimationKind;
        public int CurrentHp;
        public int MaxHp;
        public float PosX;
        public float PosY;
        public float PosZ;
        public float Yaw;
        public bool IsAlerted;
        public uint Revision;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref MonsterId);
            serializer.SerializeValue(ref Species);
            serializer.SerializeValue(ref BehaviorState);
            serializer.SerializeValue(ref TelegraphKind);
            serializer.SerializeValue(ref AnimationSequence);
            serializer.SerializeValue(ref AnimationKind);
            serializer.SerializeValue(ref CurrentHp);
            serializer.SerializeValue(ref MaxHp);
            serializer.SerializeValue(ref PosX);
            serializer.SerializeValue(ref PosY);
            serializer.SerializeValue(ref PosZ);
            serializer.SerializeValue(ref Yaw);
            serializer.SerializeValue(ref IsAlerted);
            serializer.SerializeValue(ref Revision);
        }

        public bool Equals(NetMonsterDto other)
            => MonsterId == other.MonsterId &&
               Species == other.Species &&
               BehaviorState == other.BehaviorState &&
               TelegraphKind == other.TelegraphKind &&
               AnimationSequence == other.AnimationSequence &&
               AnimationKind == other.AnimationKind &&
               CurrentHp == other.CurrentHp &&
               MaxHp == other.MaxHp &&
               IsAlerted == other.IsAlerted &&
               Math.Abs(PosX - other.PosX) < 0.04f &&
               Math.Abs(PosY - other.PosY) < 0.04f &&
               Math.Abs(PosZ - other.PosZ) < 0.04f &&
               Math.Abs(Mathf.DeltaAngle(Yaw, other.Yaw)) < 2.0f &&
               Revision == other.Revision;

        public override bool Equals(object obj) => obj is NetMonsterDto other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(MonsterId, Species, BehaviorState, TelegraphKind, CurrentHp, IsAlerted, Revision);
    }

    public struct NetEmployeeDto : INetworkSerializable, IEquatable<NetEmployeeDto>
    {
        public int EmployeeId;
        public byte Role; // 0=Cashier, 1=Pizzaiolo
        public byte Level;
        public byte MaxLevel;
        public int NextUpgradeCost;
        public bool IsAlive;
        public int CurrentHp;
        public int MaxHp;
        public byte TaskState; // EmployeeTaskState
        public byte BlockReason; // EmployeeBlockReason
        public int AssignedTaskId;
        public int TargetOrderId;
        public byte CurrentLineIndex;
        public byte UnitsCompleted;
        public byte UnitsRequired;
        public byte SkillErrorPercent;
        public bool IntentionalErrorTriggered;
        public byte WorkStep;
        public byte ActionProgressPercent;
        public float PosX;
        public float PosY;
        public float PosZ;
        public float Yaw;
        public uint Revision;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref EmployeeId);
            serializer.SerializeValue(ref Role);
            serializer.SerializeValue(ref Level);
            serializer.SerializeValue(ref MaxLevel);
            serializer.SerializeValue(ref NextUpgradeCost);
            serializer.SerializeValue(ref IsAlive);
            serializer.SerializeValue(ref CurrentHp);
            serializer.SerializeValue(ref MaxHp);
            serializer.SerializeValue(ref TaskState);
            serializer.SerializeValue(ref BlockReason);
            serializer.SerializeValue(ref AssignedTaskId);
            serializer.SerializeValue(ref TargetOrderId);
            serializer.SerializeValue(ref CurrentLineIndex);
            serializer.SerializeValue(ref UnitsCompleted);
            serializer.SerializeValue(ref UnitsRequired);
            serializer.SerializeValue(ref SkillErrorPercent);
            serializer.SerializeValue(ref IntentionalErrorTriggered);
            serializer.SerializeValue(ref WorkStep);
            serializer.SerializeValue(ref ActionProgressPercent);
            serializer.SerializeValue(ref PosX);
            serializer.SerializeValue(ref PosY);
            serializer.SerializeValue(ref PosZ);
            serializer.SerializeValue(ref Yaw);
            serializer.SerializeValue(ref Revision);
        }

        public bool Equals(NetEmployeeDto other)
            => EmployeeId == other.EmployeeId &&
               Role == other.Role &&
               Level == other.Level &&
               MaxLevel == other.MaxLevel &&
               NextUpgradeCost == other.NextUpgradeCost &&
               IsAlive == other.IsAlive &&
               CurrentHp == other.CurrentHp &&
               MaxHp == other.MaxHp &&
               TaskState == other.TaskState &&
               BlockReason == other.BlockReason &&
               AssignedTaskId == other.AssignedTaskId &&
               TargetOrderId == other.TargetOrderId &&
               CurrentLineIndex == other.CurrentLineIndex &&
               UnitsCompleted == other.UnitsCompleted &&
               UnitsRequired == other.UnitsRequired &&
               SkillErrorPercent == other.SkillErrorPercent &&
               IntentionalErrorTriggered == other.IntentionalErrorTriggered &&
               WorkStep == other.WorkStep &&
               Math.Abs(ActionProgressPercent - other.ActionProgressPercent) <= 2 &&
               Math.Abs(PosX - other.PosX) < 0.05f &&
               Math.Abs(PosY - other.PosY) < 0.05f &&
               Math.Abs(PosZ - other.PosZ) < 0.05f &&
               Math.Abs(Mathf.DeltaAngle(Yaw, other.Yaw)) < 2.0f &&
               Revision == other.Revision;

        public override bool Equals(object obj) => obj is NetEmployeeDto other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(EmployeeId, Role, Level, IsAlive, CurrentHp, TaskState, AssignedTaskId, Revision);
    }

    public struct NetRunVoteOptionDto : INetworkSerializable, IEquatable<NetRunVoteOptionDto>
    {
        public byte StageIndex;
        public byte OptionIndex;
        public byte Category;
        public bool IsMandatory;
        public bool IsResolvedWinner;
        public int VoteCount;
        public Unity.Collections.FixedString64Bytes OptionId;
        public Unity.Collections.FixedString64Bytes Title;
        public Unity.Collections.FixedString128Bytes Description;
        public Unity.Collections.FixedString32Bytes DurationTag;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref StageIndex);
            serializer.SerializeValue(ref OptionIndex);
            serializer.SerializeValue(ref Category);
            serializer.SerializeValue(ref IsMandatory);
            serializer.SerializeValue(ref IsResolvedWinner);
            serializer.SerializeValue(ref VoteCount);
            serializer.SerializeValue(ref OptionId);
            serializer.SerializeValue(ref Title);
            serializer.SerializeValue(ref Description);
            serializer.SerializeValue(ref DurationTag);
        }

        public bool Equals(NetRunVoteOptionDto other)
            => StageIndex == other.StageIndex &&
               OptionIndex == other.OptionIndex &&
               Category == other.Category &&
               IsMandatory == other.IsMandatory &&
               IsResolvedWinner == other.IsResolvedWinner &&
               VoteCount == other.VoteCount &&
               OptionId.Equals(other.OptionId) &&
               Title.Equals(other.Title) &&
               Description.Equals(other.Description) &&
               DurationTag.Equals(other.DurationTag);

        public override bool Equals(object obj) => obj is NetRunVoteOptionDto other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(StageIndex, OptionIndex, OptionId, VoteCount, IsResolvedWinner);
    }

    public struct NetPlayerIntermissionDto : INetworkSerializable, IEquatable<NetPlayerIntermissionDto>
    {
        public ulong ClientId;
        public Unity.Collections.FixedString32Bytes PlayerName;
        public bool HasVotedHindrance;
        public bool HasVotedOpportunity;
        public bool IsReady;
        public Unity.Collections.FixedString64Bytes VotedHindranceId;
        public Unity.Collections.FixedString64Bytes VotedOpportunityId;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref PlayerName);
            serializer.SerializeValue(ref HasVotedHindrance);
            serializer.SerializeValue(ref HasVotedOpportunity);
            serializer.SerializeValue(ref IsReady);
            serializer.SerializeValue(ref VotedHindranceId);
            serializer.SerializeValue(ref VotedOpportunityId);
        }

        public bool Equals(NetPlayerIntermissionDto other)
            => ClientId == other.ClientId &&
               PlayerName.Equals(other.PlayerName) &&
               HasVotedHindrance == other.HasVotedHindrance &&
               HasVotedOpportunity == other.HasVotedOpportunity &&
               IsReady == other.IsReady &&
               VotedHindranceId.Equals(other.VotedHindranceId) &&
               VotedOpportunityId.Equals(other.VotedOpportunityId);

        public override bool Equals(object obj) => obj is NetPlayerIntermissionDto other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(ClientId, HasVotedHindrance, HasVotedOpportunity, IsReady);
    }

    public struct NetRunShopOfferDto : INetworkSerializable, IEquatable<NetRunShopOfferDto>
    {
        public Unity.Collections.FixedString64Bytes OfferId;
        public byte LegacyByteId;
        public byte BenefitKind;
        public Unity.Collections.FixedString64Bytes DisplayName;
        public Unity.Collections.FixedString128Bytes Description;
        public int EffectiveCost;
        public int CurrentLevel;
        public int MaxLevel;
        public bool CanPurchase;
        public Unity.Collections.FixedString64Bytes LockReason;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref OfferId);
            serializer.SerializeValue(ref LegacyByteId);
            serializer.SerializeValue(ref BenefitKind);
            serializer.SerializeValue(ref DisplayName);
            serializer.SerializeValue(ref Description);
            serializer.SerializeValue(ref EffectiveCost);
            serializer.SerializeValue(ref CurrentLevel);
            serializer.SerializeValue(ref MaxLevel);
            serializer.SerializeValue(ref CanPurchase);
            serializer.SerializeValue(ref LockReason);
        }

        public bool Equals(NetRunShopOfferDto other)
            => OfferId.Equals(other.OfferId) &&
               LegacyByteId == other.LegacyByteId &&
               BenefitKind == other.BenefitKind &&
               DisplayName.Equals(other.DisplayName) &&
               Description.Equals(other.Description) &&
               EffectiveCost == other.EffectiveCost &&
               CurrentLevel == other.CurrentLevel &&
               MaxLevel == other.MaxLevel &&
               CanPurchase == other.CanPurchase &&
               LockReason.Equals(other.LockReason);

        public override bool Equals(object obj) => obj is NetRunShopOfferDto other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(OfferId, EffectiveCost, CurrentLevel, CanPurchase, LockReason);
    }
}
