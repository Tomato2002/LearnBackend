-- Tuyệt chiêu của Lyra (Stage 5A): Hồi máu cho đồng đội thấp máu nhất (32% MaxHP) + Hồi phục theo lượt & +15% ATK trong 2 vòng
function on_cast(ctx)
    local caster = ctx:get_caster()
    local ally = ctx:get_lowest_hp_ally()

    local heal_amount = math.floor(caster.max_hp * 0.32)
    ctx:heal(ally, heal_amount, "Sóng Thủy Triều Hồi Máu")

    local regen_tick = math.max(1, math.floor(caster.max_hp * 0.10))
    ctx:add_status(ally, "regen", regen_tick, 2, "tidal_regen", "Suối Nguồn Tái Tạo")
    ctx:add_stat_buff(ally, "atk", 1500, 2, "tidal_blessing", "Chúc Phúc Thủy Triều (+15% ATK)")
end
