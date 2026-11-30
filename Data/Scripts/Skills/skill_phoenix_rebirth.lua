-- Tuyệt chiêu của Ignis / Celestia (Stage 5A): Gây sát thương lớn, đốt cháy mục tiêu 2 lượt và gắn Ấn Bất Tử Điểu (tự hồi sinh 35% HP nếu bị hạ gục)
function on_cast(ctx)
    local caster = ctx:get_caster()
    local target = ctx:get_target()

    local raw_power = math.floor(caster.atk * 1.60)
    ctx:deal_damage(target, raw_power, "Phượng Hoàng Xung Kích")

    if target.hp > 0 then
        local burn_dmg = math.max(1, math.floor(caster.atk * 0.30))
        ctx:add_status(target, "burn", burn_dmg, 2, "phoenix_burn", "Lửa Phượng Hoàng")
    end

    if not caster:has_buff("phoenix_rebirth") then
        ctx:add_status(caster, "revive", 3500, 3, "phoenix_rebirth", "Ấn Bất Tử Điểu")
    end
end
