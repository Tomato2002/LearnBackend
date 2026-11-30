-- Tuyệt chiêu của Arthur (Stage 5A): Đập khiên gây sát thương, dựng Khiên Thánh hấp thụ sát thương (22% MaxHP) và +25% DEF trong 2 vòng
function on_cast(ctx)
    local caster = ctx:get_caster()
    local target = ctx:get_target()

    local raw_power = math.floor(caster.atk * 1.15)
    ctx:deal_damage(target, raw_power, "Khiên Thánh Đập")

    local shield_hp = math.max(1, math.floor(caster.max_hp * 0.22))
    ctx:add_shield(caster, shield_hp, 2, "holy_shield", "Khiên Ánh Sáng")
    ctx:add_stat_buff(caster, "def", 2500, 2, "holy_def_up", "Giáp Thánh Quang (+25% DEF)")
end
