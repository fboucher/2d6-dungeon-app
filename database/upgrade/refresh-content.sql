-- Manual content refresh for an existing MySQL install: docs/content-refresh.md
--
-- Drops the eight content tables. Run 1-schema.sql and then 2-data.sql right after it.
-- The player save tables, adventurers and adventures, must never be named in this file.
-- Keep this file out of database/scripts/: MySQL runs everything there on first start.
-- A new content table must be added to this list.

DROP TABLE IF EXISTS
  db2d6.weapon_manoeuvres, db2d6.weapons, db2d6.creatures, db2d6.rooms,
  db2d6.magic_potions, db2d6.magic_scrolls, db2d6.armour_pieces, db2d6.meta_table;
