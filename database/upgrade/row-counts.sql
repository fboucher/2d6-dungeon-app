-- Row counts of every table, to check a content refresh: docs/content-refresh.md
-- Read only.
SELECT 'meta_table' AS table_name, COUNT(*) AS row_count FROM db2d6.meta_table
UNION ALL
SELECT 'armour_pieces' AS table_name, COUNT(*) AS row_count FROM db2d6.armour_pieces
UNION ALL
SELECT 'magic_potions' AS table_name, COUNT(*) AS row_count FROM db2d6.magic_potions
UNION ALL
SELECT 'magic_scrolls' AS table_name, COUNT(*) AS row_count FROM db2d6.magic_scrolls
UNION ALL
SELECT 'rooms' AS table_name, COUNT(*) AS row_count FROM db2d6.rooms
UNION ALL
SELECT 'weapons' AS table_name, COUNT(*) AS row_count FROM db2d6.weapons
UNION ALL
SELECT 'weapon_manoeuvres' AS table_name, COUNT(*) AS row_count FROM db2d6.weapon_manoeuvres
UNION ALL
SELECT 'creatures' AS table_name, COUNT(*) AS row_count FROM db2d6.creatures
UNION ALL
SELECT 'adventurers' AS table_name, COUNT(*) AS row_count FROM db2d6.adventurers
UNION ALL
SELECT 'adventures' AS table_name, COUNT(*) AS row_count FROM db2d6.adventures
;
