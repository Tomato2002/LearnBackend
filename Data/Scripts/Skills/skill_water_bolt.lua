-- Kỹ năng cơ bản của Lyra (Stage 5A): Bắn tia nước 115% ATK + 25% tỉ lệ Đóng Băng (Choáng 1 lượt)
function on_cast(ctx)
    local caster = ctx:get_caster()
    local target = ctx:get_target()

    local raw_power = math.floor(caster.atk * 1.15)
    ctx:deal_damage(target, raw_power, "Tia Nước Thánh")

    if target.hp > 0 and ctx:random_int(1, 100) <= 25 then
        ctx:add_status(target, "freeze", 0, 1, "frost_freeze", "Đóng Băng")
    end
end
