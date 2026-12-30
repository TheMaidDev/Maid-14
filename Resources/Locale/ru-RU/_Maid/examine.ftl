maid-examine-name = Это же [bold]{ $name }[/bold]!
maid-examine-name-unknown = неизвестный

maid-examine-item = [bold]{ $item }[/bold]
maid-examine-item-icon = [enttex id="{ $id }" size=14]{ $item }

maid-examine-slot-head = { GENDER($ent) ->
    [female] На ее голове
    [epicene] На их головах
   *[other] На его голове
} { $item }.
maid-examine-slot-eyes = { GENDER($ent) ->
    [female] На ее глазах надеты
    [epicene] На их глазах
   *[other] На его глазах надеты
} { $item }.
maid-examine-slot-mask = { GENDER($ent) ->
    [female] На ее лице
    [epicene] На их лицах
   *[other] На его лице
} { $item }.
maid-examine-slot-neck = { GENDER($ent) ->
    [female] Вокруг ее шеи
    [epicene] Вокруг их шеи
   *[other] Вокруг его шеи
} { $item }.
maid-examine-slot-ears = { GENDER($ent) ->
    [female] На ее ушах
    [epicene] На их ушах
   *[other] На его ушах
} { $item }.
maid-examine-slot-jumpsuit = { GENDER($ent) ->
    [female] На ней
    [epicene] Они носят
   *[other] На нем
} { $item }.
maid-examine-slot-outerClothing = А также { $item }.
maid-examine-slot-back = { GENDER($ent) ->
    [female] На ее спине
    [epicene] На их спинах
   *[other] На его спине
} { $item }.
maid-examine-slot-gloves = { GENDER($ent) ->
    [female] На ее руках
    [epicene] На их руках
   *[other] На его руках
} { $item }.
maid-examine-slot-belt = { GENDER($ent) ->
    [female] На ней висит
    [epicene] На них висит
   *[other] На нем висит
} { $item }.
maid-examine-slot-shoes = { GENDER($ent) ->
    [female] На ногах у нее
    [epicene] На ногах у них
   *[other] На ногах у него
} { $item }.
maid-examine-slot-suitstorage = { GENDER($ent) ->
    [female] На ее ремне висит
    [epicene] На их ремнях висит
   *[other] На его ремне висит
} { $item }.

maid-examine-hands = { CAPITALIZE(SUBJECT($user)) } удерживает { $item }.
maid-examine-hands-empty = { CAPITALIZE(SUBJECT($user)) } ничего не держит.
