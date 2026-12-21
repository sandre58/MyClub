export const GROUP_MINI_SCHEMATIC_MAX_SLOTS = 8;

export function groupMiniSchematicSlotCount(capacity: number): {
  visibleSlots: number;
  overflow: number;
} {
  const seats = Math.max(0, Math.floor(capacity));
  const visibleSlots = Math.min(seats, GROUP_MINI_SCHEMATIC_MAX_SLOTS);
  const overflow =
    seats > GROUP_MINI_SCHEMATIC_MAX_SLOTS
      ? seats - GROUP_MINI_SCHEMATIC_MAX_SLOTS
      : 0;
  return { visibleSlots, overflow };
}
