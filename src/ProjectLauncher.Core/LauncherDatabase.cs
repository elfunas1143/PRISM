using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

public sealed class LauncherDatabase
{
    internal const int ApplicationId = 0x504C4E43;
    private static readonly string[] Migrations =
    [
        """
        CREATE TABLE profiles (
            id INTEGER PRIMARY KEY,
            name TEXT NOT NULL,
            language INTEGER NOT NULL CHECK(language IN (1, 2)),
            interfaces INTEGER NOT NULL CHECK(interfaces BETWEEN 1 AND 7),
            startup INTEGER NOT NULL CHECK(startup IN (1, 2, 4) AND (interfaces & startup) != 0)
        );
        CREATE TABLE app_state (
            id INTEGER PRIMARY KEY CHECK(id = 1),
            active_profile INTEGER NOT NULL REFERENCES profiles(id)
        );
        """,
        """
        CREATE TABLE games (
            id INTEGER PRIMARY KEY,
            source INTEGER NOT NULL CHECK(source BETWEEN 1 AND 3),
            location TEXT NOT NULL,
            location_key TEXT NOT NULL,
            title TEXT NOT NULL,
            title_key TEXT NOT NULL,
            platform TEXT NOT NULL,
            platform_key TEXT NOT NULL,
            edition TEXT NOT NULL,
            edition_key TEXT NOT NULL,
            UNIQUE(source, location_key, platform_key, edition_key)
        );
        CREATE INDEX games_title ON games(title_key, id);
        """,
        """
        ALTER TABLE profiles ADD COLUMN text_percent INTEGER NOT NULL DEFAULT 100 CHECK(text_percent IN (100, 115, 130, 145));
        ALTER TABLE profiles ADD COLUMN high_contrast INTEGER NOT NULL DEFAULT 0 CHECK(high_contrast IN (0, 1));
        ALTER TABLE profiles ADD COLUMN reduce_motion INTEGER NOT NULL DEFAULT 0 CHECK(reduce_motion IN (0, 1));
        ALTER TABLE profiles ADD COLUMN fps INTEGER NOT NULL DEFAULT 60 CHECK(fps IN (0, 30, 60, 120, 144));
        CREATE TABLE control_preferences (
            id INTEGER PRIMARY KEY CHECK(id = 1),
            symbols INTEGER NOT NULL CHECK(symbols BETWEEN 0 AND 3),
            confirm_button INTEGER NOT NULL CHECK(confirm_button BETWEEN 0 AND 3),
            back_button INTEGER NOT NULL CHECK(back_button BETWEEN 0 AND 3 AND back_button != confirm_button),
            navigation INTEGER NOT NULL CHECK(navigation BETWEEN 0 AND 2),
            sounds INTEGER NOT NULL CHECK(sounds IN (0, 1))
        );
        """,
        """
        CREATE TABLE media_objects (
            hash TEXT PRIMARY KEY CHECK(length(hash) = 64 AND hash NOT GLOB '*[^0-9A-F]*'),
            bytes INTEGER NOT NULL CHECK(bytes > 0)
        );
        CREATE TABLE game_media (
            game_id INTEGER NOT NULL REFERENCES games(id) ON DELETE CASCADE,
            kind INTEGER NOT NULL CHECK(kind BETWEEN 1 AND 14),
            slot INTEGER NOT NULL CHECK(slot >= 0 AND (kind IN (5, 12) OR slot = 0)),
            hash TEXT NOT NULL REFERENCES media_objects(hash),
            original_name TEXT NOT NULL,
            PRIMARY KEY(game_id, kind, slot),
            UNIQUE(game_id, kind, hash)
        );
        CREATE INDEX game_media_object ON game_media(hash);
        """,
        """
        ALTER TABLE profiles ADD COLUMN resource_kinds INTEGER NOT NULL DEFAULT 16383 CHECK(resource_kinds BETWEEN 0 AND 16383);
        ALTER TABLE profiles ADD COLUMN resource_download_mode INTEGER NOT NULL DEFAULT 0 CHECK(resource_download_mode IN (0, 1));
        """,
        """
        CREATE TABLE resource_downloads (
            id TEXT PRIMARY KEY CHECK(length(id) = 32 AND id NOT GLOB '*[^0-9a-f]*'),
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            game_id INTEGER NOT NULL REFERENCES games(id) ON DELETE CASCADE,
            kind INTEGER NOT NULL CHECK(kind BETWEEN 1 AND 14),
            url TEXT NOT NULL,
            name TEXT NOT NULL,
            ready INTEGER NOT NULL CHECK(ready IN (0, 1)),
            failed INTEGER NOT NULL DEFAULT 0 CHECK(failed IN (0, 1)),
            attempts INTEGER NOT NULL DEFAULT 0,
            retry_at INTEGER NOT NULL DEFAULT 0,
            etag TEXT,
            total_bytes INTEGER CHECK(total_bytes IS NULL OR total_bytes > 0),
            UNIQUE(profile_id, game_id, kind, url)
        );
        """,
        """
        CREATE TABLE metadata_preferences (
            id INTEGER PRIMARY KEY CHECK(id=1),
            mode INTEGER NOT NULL CHECK(mode BETWEEN 0 AND 2),
            retry_at INTEGER NOT NULL DEFAULT 0
        );
        CREATE TABLE game_metadata (
            game_id INTEGER PRIMARY KEY REFERENCES games(id) ON DELETE CASCADE,
            details TEXT NOT NULL,
            manual_fields INTEGER NOT NULL CHECK(manual_fields BETWEEN 0 AND 127),
            match_source TEXT
        );
        CREATE TABLE metadata_requests (
            game_id INTEGER PRIMARY KEY REFERENCES games(id) ON DELETE CASCADE,
            revision TEXT NOT NULL,
            title TEXT NOT NULL,
            language INTEGER NOT NULL CHECK(language IN (1,2)),
            manual INTEGER NOT NULL CHECK(manual IN (0,1)),
            state INTEGER NOT NULL DEFAULT 0 CHECK(state BETWEEN 0 AND 5),
            retry_at INTEGER NOT NULL DEFAULT 0,
            proposals TEXT
        );
        """,
        """
        ALTER TABLE metadata_preferences ADD COLUMN sources INTEGER NOT NULL DEFAULT 3 CHECK(sources BETWEEN 1 AND 3);
        ALTER TABLE metadata_preferences ADD COLUMN prefer_local INTEGER NOT NULL DEFAULT 1 CHECK(prefer_local IN (0,1));
        """,
        """
        CREATE TABLE interface_tutorials (
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            interface INTEGER NOT NULL CHECK(interface IN (1,2,4)),
            PRIMARY KEY(profile_id, interface)
        );
        """,
        """
        CREATE TABLE steam_installations (
            game_id INTEGER PRIMARY KEY REFERENCES games(id) ON DELETE CASCADE,
            app_id INTEGER NOT NULL UNIQUE CHECK(app_id BETWEEN 1 AND 4294967295),
            install_path TEXT
        );
        CREATE TABLE steam_scan_settings (
            id INTEGER PRIMARY KEY CHECK(id=1),
            client_path TEXT NOT NULL,
            auto_refresh INTEGER NOT NULL CHECK(auto_refresh IN (0, 1))
        );
        """,
        """
        CREATE TABLE game_media_edits (
            game_id INTEGER NOT NULL,
            kind INTEGER NOT NULL,
            slot INTEGER NOT NULL,
            hash TEXT NOT NULL REFERENCES media_objects(hash),
            PRIMARY KEY(game_id, kind, slot),
            FOREIGN KEY(game_id, kind, slot) REFERENCES game_media(game_id, kind, slot) ON DELETE CASCADE
        );
        CREATE INDEX game_media_edits_object ON game_media_edits(hash);
        CREATE TRIGGER forget_replaced_media_edit AFTER UPDATE OF hash ON game_media WHEN OLD.hash <> NEW.hash
        BEGIN
            DELETE FROM game_media_edits WHERE game_id=OLD.game_id AND kind=OLD.kind AND slot=OLD.slot;
        END;
        """,
        """
        CREATE TABLE game_metadata_expanded (
            game_id INTEGER PRIMARY KEY REFERENCES games(id) ON DELETE CASCADE,
            details TEXT NOT NULL,
            manual_fields INTEGER NOT NULL CHECK(manual_fields BETWEEN 0 AND 2147483647),
            match_source TEXT
        );
        INSERT INTO game_metadata_expanded SELECT game_id, details, manual_fields, match_source FROM game_metadata;
        DROP TABLE game_metadata;
        ALTER TABLE game_metadata_expanded RENAME TO game_metadata;
        """,
        """
        CREATE TABLE profile_game_preferences (
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            game_id INTEGER NOT NULL REFERENCES games(id) ON DELETE CASCADE,
            favorite INTEGER NOT NULL CHECK(favorite IN (0,1)),
            rating INTEGER CHECK(rating BETWEEN 1 AND 5),
            status INTEGER NOT NULL CHECK(status BETWEEN 0 AND 3),
            PRIMARY KEY(profile_id, game_id)
        );
        CREATE INDEX profile_game_preferences_game ON profile_game_preferences(game_id);
        """,
        """
        CREATE TABLE epic_installations (
            game_id INTEGER PRIMARY KEY REFERENCES games(id) ON DELETE CASCADE,
            product_key TEXT NOT NULL COLLATE NOCASE UNIQUE,
            install_path TEXT
        );
        CREATE TABLE epic_scan_settings (
            id INTEGER PRIMARY KEY CHECK(id=1),
            manifests_folder TEXT NOT NULL,
            auto_refresh INTEGER NOT NULL CHECK(auto_refresh IN (0, 1))
        );
        """,
        """
        ALTER TABLE resource_downloads ADD COLUMN commons_page TEXT;
        ALTER TABLE resource_downloads ADD COLUMN commons_sha1 TEXT;
        ALTER TABLE game_media ADD COLUMN commons_page TEXT;
        """,
        """
        CREATE TABLE artwork_preferences (
            id INTEGER PRIMARY KEY CHECK(id=1),
            region INTEGER NOT NULL CHECK(region BETWEEN 0 AND 5)
        );
        CREATE TABLE artwork_region_overrides (
            game_id INTEGER PRIMARY KEY REFERENCES games(id) ON DELETE CASCADE,
            region INTEGER NOT NULL CHECK(region BETWEEN 0 AND 5)
        );
        """,
        """
        CREATE TABLE resource_storage_settings (
            id INTEGER PRIMARY KEY CHECK(id=1),
            prefer_portable INTEGER NOT NULL CHECK(prefer_portable IN (0,1))
        );
        """,
        """
        CREATE TABLE game_sessions (
            id INTEGER PRIMARY KEY,
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            game_id INTEGER NOT NULL REFERENCES games(id) ON DELETE CASCADE,
            launched_at INTEGER NOT NULL,
            observed_from INTEGER,
            observed_until INTEGER,
            open INTEGER NOT NULL CHECK(open IN (0,1)),
            CHECK((observed_from IS NULL) = (observed_until IS NULL) AND (observed_until IS NULL OR observed_until >= observed_from))
        );
        CREATE INDEX game_sessions_profile_game ON game_sessions(profile_id, game_id, launched_at);
        """,
        """
        CREATE TABLE emulators (
            id INTEGER PRIMARY KEY,
            name TEXT NOT NULL,
            name_key TEXT NOT NULL UNIQUE,
            executable TEXT NOT NULL,
            arguments TEXT NOT NULL
        );
        CREATE TABLE emulator_platforms (
            emulator_id INTEGER NOT NULL REFERENCES emulators(id) ON DELETE CASCADE,
            platform TEXT NOT NULL,
            platform_key TEXT NOT NULL,
            is_default INTEGER NOT NULL CHECK(is_default IN (0,1)),
            PRIMARY KEY(emulator_id, platform_key)
        );
        CREATE UNIQUE INDEX emulator_platform_default ON emulator_platforms(platform_key) WHERE is_default=1;
        CREATE TABLE game_emulator_choice (
            game_id INTEGER PRIMARY KEY REFERENCES games(id) ON DELETE CASCADE,
            emulator_id INTEGER NOT NULL REFERENCES emulators(id) ON DELETE CASCADE
        );
        CREATE TABLE game_emulator_arguments (
            game_id INTEGER NOT NULL REFERENCES games(id) ON DELETE CASCADE,
            emulator_id INTEGER NOT NULL REFERENCES emulators(id) ON DELETE CASCADE,
            arguments TEXT NOT NULL,
            PRIMARY KEY(game_id, emulator_id)
        );
        """,
        """
        CREATE TABLE grid_preferences (
            profile_id INTEGER PRIMARY KEY REFERENCES profiles(id) ON DELETE CASCADE,
            collection TEXT NOT NULL,
            navigation INTEGER NOT NULL CHECK(navigation BETWEEN 0 AND 2),
            tile_size INTEGER NOT NULL CHECK(tile_size BETWEEN 0 AND 2)
        );
        """,
        """
        CREATE TABLE grid_cells (
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            slot INTEGER NOT NULL CHECK(slot BETWEEN 0 AND 999999),
            game_id INTEGER NOT NULL REFERENCES games(id) ON DELETE CASCADE,
            PRIMARY KEY(profile_id, slot),
            UNIQUE(profile_id, game_id)
        );
        CREATE INDEX grid_cells_game ON grid_cells(game_id);
        """,
        """
        CREATE TABLE grid_folders (
            id INTEGER PRIMARY KEY,
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            name TEXT NOT NULL,
            automatic INTEGER NOT NULL CHECK(automatic IN (0,1)),
            filter TEXT,
            full_screen INTEGER NOT NULL CHECK(full_screen IN (0,1)),
            CHECK((automatic = 1) = (filter IS NOT NULL))
        );
        CREATE INDEX grid_folders_profile ON grid_folders(profile_id);
        CREATE TABLE grid_folder_games (
            folder_id INTEGER NOT NULL REFERENCES grid_folders(id) ON DELETE CASCADE,
            game_id INTEGER NOT NULL REFERENCES games(id) ON DELETE CASCADE,
            position INTEGER NOT NULL,
            PRIMARY KEY(folder_id, game_id)
        );
        CREATE INDEX grid_folder_games_game ON grid_folder_games(game_id);
        CREATE TABLE grid_cells_v2 (
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            slot INTEGER NOT NULL CHECK(slot BETWEEN 0 AND 999999),
            game_id INTEGER REFERENCES games(id) ON DELETE CASCADE,
            folder_id INTEGER REFERENCES grid_folders(id) ON DELETE CASCADE,
            PRIMARY KEY(profile_id, slot),
            UNIQUE(profile_id, game_id),
            UNIQUE(profile_id, folder_id),
            CHECK((game_id IS NULL) <> (folder_id IS NULL))
        );
        INSERT INTO grid_cells_v2(profile_id, slot, game_id) SELECT profile_id, slot, game_id FROM grid_cells;
        DROP TABLE grid_cells;
        ALTER TABLE grid_cells_v2 RENAME TO grid_cells;
        CREATE INDEX grid_cells_game ON grid_cells(game_id);
        CREATE INDEX grid_cells_folder ON grid_cells(folder_id);
        """,
        """
        CREATE TABLE grid_widgets (
            id INTEGER PRIMARY KEY,
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            kind INTEGER NOT NULL CHECK(kind BETWEEN 1 AND 4),
            media TEXT,
            CHECK((kind = 4) = (media IS NOT NULL))
        );
        CREATE INDEX grid_widgets_profile ON grid_widgets(profile_id);
        CREATE TABLE grid_cells_v3 (
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            slot INTEGER NOT NULL CHECK(slot BETWEEN 0 AND 999999),
            game_id INTEGER REFERENCES games(id) ON DELETE CASCADE,
            folder_id INTEGER REFERENCES grid_folders(id) ON DELETE CASCADE,
            widget_id INTEGER REFERENCES grid_widgets(id) ON DELETE CASCADE,
            PRIMARY KEY(profile_id, slot),
            UNIQUE(profile_id, game_id),
            UNIQUE(profile_id, folder_id),
            UNIQUE(profile_id, widget_id),
            CHECK((game_id IS NOT NULL) + (folder_id IS NOT NULL) + (widget_id IS NOT NULL) = 1)
        );
        INSERT INTO grid_cells_v3(profile_id, slot, game_id, folder_id) SELECT profile_id, slot, game_id, folder_id FROM grid_cells;
        DROP TABLE grid_cells;
        ALTER TABLE grid_cells_v3 RENAME TO grid_cells;
        CREATE INDEX grid_cells_game ON grid_cells(game_id);
        CREATE INDEX grid_cells_folder ON grid_cells(folder_id);
        CREATE INDEX grid_cells_widget ON grid_cells(widget_id);
        """,
        """
        CREATE TABLE game_physical_formats (
            game_id INTEGER PRIMARY KEY REFERENCES games(id) ON DELETE CASCADE,
            format TEXT NOT NULL CHECK(length(format) BETWEEN 1 AND 40)
        );
        """,
        """
        CREATE TABLE manual_positions (
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            game_id INTEGER NOT NULL REFERENCES games(id) ON DELETE CASCADE,
            page INTEGER NOT NULL CHECK(page >= 0),
            PRIMARY KEY(profile_id, game_id)
        );
        """,
        """
        CREATE TABLE game_physical_dimensions (
            game_id INTEGER PRIMARY KEY REFERENCES games(id) ON DELETE CASCADE,
            width REAL NOT NULL CHECK(width BETWEEN 1 AND 600),
            height REAL NOT NULL CHECK(height BETWEEN 1 AND 600),
            depth REAL NOT NULL CHECK(depth BETWEEN 0.5 AND 600)
        );
        """,
        """
        CREATE TABLE shelf_preferences (
            profile_id INTEGER PRIMARY KEY REFERENCES profiles(id) ON DELETE CASCADE,
            settings TEXT NOT NULL
        );
        CREATE TABLE user_collections (
            id INTEGER PRIMARY KEY,
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            name TEXT NOT NULL COLLATE NOCASE CHECK(length(name) BETWEEN 1 AND 80),
            filter TEXT,
            UNIQUE(profile_id, name)
        );
        CREATE TABLE user_collection_games (
            collection_id INTEGER NOT NULL REFERENCES user_collections(id) ON DELETE CASCADE,
            game_id INTEGER NOT NULL REFERENCES games(id) ON DELETE CASCADE,
            position INTEGER NOT NULL CHECK(position >= 0),
            PRIMARY KEY(collection_id, game_id)
        );
        CREATE TABLE shelf_rows (
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            shelf_key TEXT NOT NULL,
            position INTEGER NOT NULL CHECK(position >= 0),
            PRIMARY KEY(profile_id, shelf_key)
        );
        CREATE TABLE shelf_game_positions (
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            shelf_key TEXT NOT NULL,
            game_id INTEGER NOT NULL REFERENCES games(id) ON DELETE CASCADE,
            position INTEGER NOT NULL CHECK(position >= 0),
            PRIMARY KEY(profile_id, shelf_key, game_id)
        );
        CREATE TABLE shelf_decorations (
            id INTEGER PRIMARY KEY,
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            kind INTEGER NOT NULL CHECK(kind BETWEEN 1 AND 4),
            media TEXT,
            x REAL NOT NULL CHECK(x BETWEEN 0 AND 100000),
            y REAL NOT NULL CHECK(y BETWEEN 0 AND 1),
            scale REAL NOT NULL CHECK(scale BETWEEN 0.25 AND 4),
            rotation REAL NOT NULL CHECK(rotation BETWEEN -180 AND 180),
            CHECK((kind = 4) = (media IS NOT NULL))
        );
        """,
        """
        CREATE TABLE xmb_preferences (
            profile_id INTEGER PRIMARY KEY REFERENCES profiles(id) ON DELETE CASCADE,
            settings TEXT NOT NULL
        );
        CREATE TABLE xmb_game_representations (
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            game_id INTEGER NOT NULL REFERENCES games(id) ON DELETE CASCADE,
            representation INTEGER NOT NULL CHECK(representation BETWEEN 0 AND 2),
            PRIMARY KEY(profile_id, game_id)
        );
        """,
        """
        CREATE TABLE music_albums (
            id INTEGER PRIMARY KEY,
            title TEXT NOT NULL CHECK(length(title) BETWEEN 1 AND 300),
            artist TEXT NOT NULL DEFAULT '' CHECK(length(artist) <= 300),
            year TEXT NOT NULL DEFAULT '' CHECK(length(year) <= 20),
            genre TEXT NOT NULL DEFAULT '' CHECK(length(genre) <= 120),
            kind INTEGER NOT NULL CHECK(kind BETWEEN 0 AND 9),
            cover TEXT,
            back TEXT,
            vinyl TEXT,
            cd TEXT,
            added INTEGER NOT NULL
        );
        CREATE INDEX music_albums_kind ON music_albums(kind);
        CREATE TABLE music_tracks (
            id INTEGER PRIMARY KEY,
            album_id INTEGER NOT NULL REFERENCES music_albums(id) ON DELETE CASCADE,
            title TEXT NOT NULL CHECK(length(title) BETWEEN 1 AND 300),
            artist TEXT NOT NULL DEFAULT '' CHECK(length(artist) <= 300),
            disc INTEGER NOT NULL DEFAULT 1 CHECK(disc BETWEEN 1 AND 99),
            number INTEGER NOT NULL DEFAULT 0 CHECK(number BETWEEN 0 AND 9999),
            duration_ms INTEGER NOT NULL DEFAULT 0 CHECK(duration_ms >= 0),
            path TEXT NOT NULL UNIQUE COLLATE NOCASE
        );
        CREATE INDEX music_tracks_album ON music_tracks(album_id, disc, number);
        CREATE TABLE music_favorite_albums (
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            album_id INTEGER NOT NULL REFERENCES music_albums(id) ON DELETE CASCADE,
            PRIMARY KEY(profile_id, album_id)
        );
        CREATE TABLE music_favorite_tracks (
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            track_id INTEGER NOT NULL REFERENCES music_tracks(id) ON DELETE CASCADE,
            PRIMARY KEY(profile_id, track_id)
        );
        CREATE TABLE music_playlists (
            id INTEGER PRIMARY KEY,
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            name TEXT NOT NULL COLLATE NOCASE CHECK(length(name) BETWEEN 1 AND 80),
            UNIQUE(profile_id, name)
        );
        CREATE TABLE music_playlist_tracks (
            playlist_id INTEGER NOT NULL REFERENCES music_playlists(id) ON DELETE CASCADE,
            position INTEGER NOT NULL CHECK(position >= 0),
            track_id INTEGER NOT NULL REFERENCES music_tracks(id) ON DELETE CASCADE,
            PRIMARY KEY(playlist_id, position)
        );
        CREATE TABLE music_plays (
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            track_id INTEGER NOT NULL REFERENCES music_tracks(id) ON DELETE CASCADE,
            plays INTEGER NOT NULL DEFAULT 0 CHECK(plays >= 0),
            seconds INTEGER NOT NULL DEFAULT 0 CHECK(seconds >= 0),
            last_played INTEGER NOT NULL DEFAULT 0,
            PRIMARY KEY(profile_id, track_id)
        );
        CREATE TABLE music_preferences (
            profile_id INTEGER PRIMARY KEY REFERENCES profiles(id) ON DELETE CASCADE,
            settings TEXT NOT NULL
        );
        """,
        """
        ALTER TABLE music_albums ADD COLUMN source TEXT CHECK(source IS NULL OR length(source) <= 500);
        CREATE UNIQUE INDEX music_albums_source ON music_albums(source) WHERE source IS NOT NULL;
        CREATE TABLE game_soundtracks (
            game_id INTEGER NOT NULL REFERENCES games(id) ON DELETE CASCADE,
            album_id INTEGER NOT NULL REFERENCES music_albums(id) ON DELETE CASCADE,
            added INTEGER NOT NULL,
            PRIMARY KEY(game_id, album_id)
        );
        CREATE INDEX game_soundtracks_album ON game_soundtracks(album_id);
        """,
        """
        CREATE TABLE game_videos (
            id INTEGER PRIMARY KEY,
            game_id INTEGER NOT NULL REFERENCES games(id) ON DELETE CASCADE,
            title TEXT NOT NULL CHECK(length(title) BETWEEN 1 AND 200),
            kind INTEGER NOT NULL CHECK(kind BETWEEN 0 AND 5),
            source TEXT NOT NULL CHECK(length(source) BETWEEN 1 AND 1000),
            channel TEXT NOT NULL DEFAULT '' CHECK(length(channel) <= 200),
            duration_ms INTEGER NOT NULL DEFAULT 0 CHECK(duration_ms >= 0),
            video_file TEXT CHECK(video_file IS NULL OR length(video_file) <= 1000),
            audio_file TEXT CHECK(audio_file IS NULL OR length(audio_file) <= 1000),
            thumbnail BLOB CHECK(thumbnail IS NULL OR length(thumbnail) <= 4000000),
            added INTEGER NOT NULL,
            UNIQUE(game_id, source)
        );
        CREATE INDEX game_videos_source ON game_videos(source);
        CREATE TABLE video_preferences (
            profile_id INTEGER PRIMARY KEY REFERENCES profiles(id) ON DELETE CASCADE,
            settings TEXT NOT NULL
        );
        """,
        """
        CREATE TABLE windows_preferences (
            id INTEGER PRIMARY KEY CHECK(id = 1),
            settings TEXT NOT NULL
        );
        CREATE TABLE external_apps (
            id INTEGER PRIMARY KEY,
            name TEXT NOT NULL CHECK(length(name) BETWEEN 1 AND 120),
            path TEXT NOT NULL CHECK(length(path) BETWEEN 1 AND 1000),
            arguments TEXT NOT NULL DEFAULT '' CHECK(length(arguments) <= 2000),
            added INTEGER NOT NULL
        );
        """,
        """
        CREATE TABLE community_packages (
            id TEXT PRIMARY KEY CHECK(length(id) BETWEEN 3 AND 64),
            manifest TEXT NOT NULL,
            enabled INTEGER NOT NULL DEFAULT 1,
            official INTEGER NOT NULL DEFAULT 0,
            installed INTEGER NOT NULL
        );
        CREATE TABLE package_choices (
            slot TEXT PRIMARY KEY CHECK(length(slot) BETWEEN 1 AND 100),
            package_id TEXT NOT NULL REFERENCES community_packages(id) ON DELETE CASCADE,
            file TEXT NOT NULL
        );
        """,
        """
        CREATE TABLE control_shortcuts (
            action INTEGER PRIMARY KEY CHECK(action BETWEEN 0 AND 5),
            button INTEGER CHECK(button BETWEEN 0 AND 20),
            key INTEGER CHECK(key > 0)
        );
        """,
        // R3: five icon sizes and the Grid appearance; folder opening and look; widgets of several cells and shortcuts to
        // applications and music; the icon of each game. grid_widgets is rebuilt together with grid_cells, its child, so
        // dropping the old table never cascades to the cells.
        """
        CREATE TABLE grid_preferences_v2 (
            profile_id INTEGER PRIMARY KEY REFERENCES profiles(id) ON DELETE CASCADE,
            collection TEXT NOT NULL,
            navigation INTEGER NOT NULL CHECK(navigation BETWEEN 0 AND 2),
            tile_size INTEGER NOT NULL CHECK(tile_size BETWEEN 0 AND 4),
            appearance TEXT NOT NULL DEFAULT '{}'
        );
        INSERT INTO grid_preferences_v2(profile_id, collection, navigation, tile_size) SELECT profile_id, collection, navigation, tile_size FROM grid_preferences;
        DROP TABLE grid_preferences;
        ALTER TABLE grid_preferences_v2 RENAME TO grid_preferences;
        ALTER TABLE grid_folders ADD COLUMN open_mode INTEGER CHECK(open_mode BETWEEN 0 AND 2);
        ALTER TABLE grid_folders ADD COLUMN look INTEGER NOT NULL DEFAULT 0 CHECK(look BETWEEN 0 AND 2);
        ALTER TABLE grid_folders ADD COLUMN image TEXT;
        ALTER TABLE grid_folders ADD COLUMN platform TEXT;
        UPDATE grid_folders SET open_mode = CASE full_screen WHEN 1 THEN 2 ELSE 1 END;
        CREATE TABLE grid_widgets_v2 (
            id INTEGER PRIMARY KEY,
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            kind INTEGER NOT NULL CHECK(kind BETWEEN 1 AND 6),
            media TEXT,
            width INTEGER NOT NULL DEFAULT 1 CHECK(width BETWEEN 1 AND 4),
            height INTEGER NOT NULL DEFAULT 1 CHECK(height BETWEEN 1 AND 3),
            target TEXT,
            CHECK((kind = 4) = (media IS NOT NULL)),
            CHECK((kind IN (5, 6)) = (target IS NOT NULL))
        );
        INSERT INTO grid_widgets_v2(id, profile_id, kind, media) SELECT id, profile_id, kind, media FROM grid_widgets;
        CREATE TABLE grid_cells_v4 (
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            slot INTEGER NOT NULL CHECK(slot BETWEEN 0 AND 999999),
            game_id INTEGER REFERENCES games(id) ON DELETE CASCADE,
            folder_id INTEGER REFERENCES grid_folders(id) ON DELETE CASCADE,
            widget_id INTEGER REFERENCES grid_widgets_v2(id) ON DELETE CASCADE,
            PRIMARY KEY(profile_id, slot),
            UNIQUE(profile_id, game_id),
            UNIQUE(profile_id, folder_id),
            UNIQUE(profile_id, widget_id),
            CHECK((game_id IS NOT NULL) + (folder_id IS NOT NULL) + (widget_id IS NOT NULL) = 1)
        );
        INSERT INTO grid_cells_v4(profile_id, slot, game_id, folder_id, widget_id) SELECT profile_id, slot, game_id, folder_id, widget_id FROM grid_cells;
        DROP TABLE grid_cells;
        DROP TABLE grid_widgets;
        ALTER TABLE grid_widgets_v2 RENAME TO grid_widgets;
        ALTER TABLE grid_cells_v4 RENAME TO grid_cells;
        CREATE INDEX grid_widgets_profile ON grid_widgets(profile_id);
        CREATE INDEX grid_cells_game ON grid_cells(game_id);
        CREATE INDEX grid_cells_folder ON grid_cells(folder_id);
        CREATE INDEX grid_cells_widget ON grid_cells(widget_id);
        CREATE TABLE grid_game_icons (
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            game_id INTEGER NOT NULL REFERENCES games(id) ON DELETE CASCADE,
            style INTEGER NOT NULL CHECK(style BETWEEN 0 AND 2),
            background TEXT,
            PRIMARY KEY(profile_id, game_id)
        );
        CREATE INDEX grid_game_icons_game ON grid_game_icons(game_id);
        """,
        // R4.2: the PAL PlayStation jewel case is retired. Games that chose it keep their choice on the shared jewel
        // case, or on the multi-disc one when their metadata has more than one disc; custom dimensions, artwork and
        // region are untouched. A package model chosen for the PAL case moves to the jewel case unless it has its own.
        """
        UPDATE game_physical_formats SET format = CASE
            WHEN COALESCE((SELECT CAST(json_extract(m.details, '$.DiscCount') AS INTEGER) FROM game_metadata m
                WHERE m.game_id = game_physical_formats.game_id), 1) > 1 THEN 'cd-jewel-multi' ELSE 'cd-jewel' END
            WHERE format = 'ps1-pal';
        UPDATE OR IGNORE package_choices SET slot = 'model:cd-jewel' WHERE slot = 'model:ps1-pal';
        DELETE FROM package_choices WHERE slot = 'model:ps1-pal';
        """,
        // R4.2: the European DS case is retired the same way; its games keep the DS case.
        """
        UPDATE game_physical_formats SET format = 'ds-case' WHERE format = 'ds-eu';
        UPDATE OR IGNORE package_choices SET slot = 'model:ds-case' WHERE slot = 'model:ds-eu';
        DELETE FROM package_choices WHERE slot = 'model:ds-eu';
        """,
        // R5: decorations are stickers on the shelf (base) or posters on the wall, which may hang left of the shelf, and
        // each shelf can carry a logo on its plaque, shared by every profile. SQLite cannot change a CHECK, so the table
        // is rebuilt with its rows.
        """
        CREATE TABLE shelf_decorations_r5 (
            id INTEGER PRIMARY KEY,
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            kind INTEGER NOT NULL CHECK(kind BETWEEN 1 AND 4),
            media TEXT,
            x REAL NOT NULL CHECK(x BETWEEN -2000 AND 100000),
            y REAL NOT NULL CHECK(y BETWEEN 0 AND 1),
            scale REAL NOT NULL CHECK(scale BETWEEN 0.25 AND 4),
            rotation REAL NOT NULL CHECK(rotation BETWEEN -180 AND 180),
            place INTEGER NOT NULL DEFAULT 0 CHECK(place IN (0, 1)),
            CHECK((kind = 4) = (media IS NOT NULL)),
            CHECK(place = 1 OR x >= 0)
        );
        INSERT INTO shelf_decorations_r5(id, profile_id, kind, media, x, y, scale, rotation, place)
            SELECT id, profile_id, kind, media, x, y, scale, rotation, 0 FROM shelf_decorations;
        DROP TABLE shelf_decorations;
        ALTER TABLE shelf_decorations_r5 RENAME TO shelf_decorations;
        CREATE TABLE shelf_logos (
            shelf_key TEXT PRIMARY KEY,
            media TEXT NOT NULL
        );
        """,
        // R7: the order and switch of each artwork provider (credentials never live here, see ProviderCredentials),
        // and the platform whose shelf shows a game, apart from the platform it runs on.
        """
        CREATE TABLE artwork_providers (
            provider TEXT PRIMARY KEY CHECK(length(provider) BETWEEN 1 AND 40),
            position INTEGER NOT NULL,
            enabled INTEGER NOT NULL CHECK(enabled IN (0, 1))
        );
        CREATE TABLE game_display_platforms (
            game_id INTEGER PRIMARY KEY REFERENCES games(id) ON DELETE CASCADE,
            platform TEXT NOT NULL CHECK(length(trim(platform)) BETWEEN 1 AND 120)
        );
        """,
        """
        CREATE TABLE game_artwork_locks (
            game_id INTEGER PRIMARY KEY REFERENCES games(id) ON DELETE CASCADE
        );
        ALTER TABLE game_media ADD COLUMN source_provider TEXT;
        ALTER TABLE game_media ADD COLUMN source_image TEXT;
        ALTER TABLE game_media ADD COLUMN source_label TEXT;
        """,
        """
        ALTER TABLE music_playlists ADD COLUMN image TEXT;
        ALTER TABLE music_tracks ADD COLUMN source TEXT CHECK(source IS NULL OR length(source) <= 64);
        UPDATE music_tracks SET source = substr(path, 9) WHERE path LIKE 'youtube:%';
        """,
        // R15: each profile's avatar, a default one by key or the user's own picture (a small PNG kept in the database,
        // so it travels with backups).
        """
        ALTER TABLE profiles ADD COLUMN avatar_preset TEXT CHECK(avatar_preset IS NULL OR length(avatar_preset) BETWEEN 1 AND 32);
        ALTER TABLE profiles ADD COLUMN avatar_image BLOB CHECK(avatar_image IS NULL OR length(avatar_image) BETWEEN 8 AND 524288);
        """,
        // R16: each profile's sound settings: interface and ambient volumes, game music volume and the sound pack.
        """
        CREATE TABLE sound_preferences (
            profile_id INTEGER PRIMARY KEY REFERENCES profiles(id) ON DELETE CASCADE,
            settings TEXT NOT NULL
        );
        """,
        // R17: the graphics profile and options of this computer, and the image cache limit (one row).
        """
        CREATE TABLE graphics_preferences (
            id INTEGER PRIMARY KEY CHECK (id = 1),
            settings TEXT NOT NULL
        );
        """,
        // The game (and its platform) a soundtrack was imported for: one game's versions are shown together. Soundtracks
        // already associated with a library game take that game's title and platform.
        """
        ALTER TABLE music_albums ADD COLUMN game_title TEXT CHECK(game_title IS NULL OR length(game_title) BETWEEN 1 AND 300);
        ALTER TABLE music_albums ADD COLUMN game_platform TEXT CHECK(game_platform IS NULL OR length(game_platform) BETWEEN 1 AND 120);
        UPDATE music_albums SET
            game_title = (SELECT NULLIF(substr(trim(g.title), 1, 300), '') FROM game_soundtracks s JOIN games g ON g.id = s.game_id WHERE s.album_id = music_albums.id ORDER BY s.added, s.game_id LIMIT 1),
            game_platform = (SELECT NULLIF(substr(trim(g.platform), 1, 120), '') FROM game_soundtracks s JOIN games g ON g.id = s.game_id WHERE s.album_id = music_albums.id ORDER BY s.added, s.game_id LIMIT 1)
        WHERE kind = 0 AND EXISTS(SELECT 1 FROM game_soundtracks s WHERE s.album_id = music_albums.id);
        """,
        // How PC games without a format of their own are shown: 0 the digital booklet, 1 the PC big box (one row).
        """
        CREATE TABLE physical_preferences (
            id INTEGER PRIMARY KEY CHECK (id = 1),
            pc_format INTEGER NOT NULL DEFAULT 0 CHECK (pc_format IN (0, 1))
        );
        """,
        // Album art (0 front, 1 back, 2 record): whether the user chose it (the automatic search never replaces it) and
        // where it came from; and the order of the providers for each part.
        """
        CREATE TABLE music_art_origins (
            album_id INTEGER NOT NULL REFERENCES music_albums(id) ON DELETE CASCADE,
            art INTEGER NOT NULL CHECK(art BETWEEN 0 AND 2),
            manual INTEGER NOT NULL CHECK(manual IN (0, 1)),
            provider TEXT CHECK(provider IS NULL OR length(provider) BETWEEN 1 AND 40),
            image TEXT CHECK(image IS NULL OR length(image) <= 2048),
            label TEXT CHECK(label IS NULL OR length(label) <= 300),
            PRIMARY KEY(album_id, art)
        );
        CREATE TABLE music_artwork_priority (
            art INTEGER NOT NULL CHECK(art BETWEEN 0 AND 2),
            provider TEXT NOT NULL CHECK(length(provider) BETWEEN 1 AND 40),
            position INTEGER NOT NULL,
            PRIMARY KEY(art, provider)
        );
        """,
        // Edit the interface (2026-12-15): the Grid shows a named collection (or every game when it is NULL).
        """
        ALTER TABLE grid_preferences ADD COLUMN collection_id INTEGER REFERENCES user_collections(id) ON DELETE SET NULL;
        """,
        """
        ALTER TABLE games ADD COLUMN archived INTEGER NOT NULL DEFAULT 0 CHECK(archived IN (0,1));
        ALTER TABLE profile_game_preferences ADD COLUMN hidden INTEGER NOT NULL DEFAULT 0 CHECK(hidden IN (0,1));
        CREATE TABLE hidden_game_views (profile_id INTEGER PRIMARY KEY REFERENCES profiles(id) ON DELETE CASCADE);
        CREATE TABLE game_exclusions (
            source INTEGER NOT NULL,
            identity TEXT NOT NULL COLLATE NOCASE,
            title TEXT NOT NULL,
            PRIMARY KEY(source, identity)
        );
        """,
        """
        CREATE TABLE grid_widgets_v3 (
            id INTEGER PRIMARY KEY,
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            kind INTEGER NOT NULL CHECK(kind BETWEEN 1 AND 7),
            media TEXT,
            width INTEGER NOT NULL DEFAULT 1 CHECK(width BETWEEN 1 AND 4),
            height INTEGER NOT NULL DEFAULT 1 CHECK(height BETWEEN 1 AND 3),
            target TEXT,
            clock TEXT,
            CHECK((kind = 4) = (media IS NOT NULL)),
            CHECK((kind IN (5, 6)) = (target IS NOT NULL)),
            CHECK(kind = 1 OR clock IS NULL)
        );
        INSERT INTO grid_widgets_v3(id, profile_id, kind, media, width, height, target)
            SELECT id, profile_id, kind, media, width, height, target FROM grid_widgets;
        CREATE TABLE grid_cells_v5 (
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            slot INTEGER NOT NULL CHECK(slot BETWEEN 0 AND 999999),
            game_id INTEGER REFERENCES games(id) ON DELETE CASCADE,
            folder_id INTEGER REFERENCES grid_folders(id) ON DELETE CASCADE,
            widget_id INTEGER REFERENCES grid_widgets_v3(id) ON DELETE CASCADE,
            PRIMARY KEY(profile_id, slot),
            UNIQUE(profile_id, game_id),
            UNIQUE(profile_id, folder_id),
            UNIQUE(profile_id, widget_id),
            CHECK((game_id IS NOT NULL) + (folder_id IS NOT NULL) + (widget_id IS NOT NULL) = 1)
        );
        INSERT INTO grid_cells_v5 SELECT profile_id, slot, game_id, folder_id, widget_id FROM grid_cells;
        DROP TABLE grid_cells;
        DROP TABLE grid_widgets;
        ALTER TABLE grid_widgets_v3 RENAME TO grid_widgets;
        ALTER TABLE grid_cells_v5 RENAME TO grid_cells;
        CREATE INDEX grid_widgets_profile ON grid_widgets(profile_id);
        CREATE INDEX grid_cells_game ON grid_cells(game_id);
        CREATE INDEX grid_cells_folder ON grid_cells(folder_id);
        CREATE INDEX grid_cells_widget ON grid_cells(widget_id);
        """,
        """
        ALTER TABLE grid_widgets ADD COLUMN analog_clock TEXT CHECK(analog_clock IS NULL OR kind = 7);
        """,
        """
        ALTER TABLE grid_widgets ADD COLUMN play_time TEXT CHECK(play_time IS NULL OR kind = 3);
        """,
        // 2026-12-16: the random game widget (kind 8). The kind's limit lives in the table, so it is rebuilt with its cells.
        """
        CREATE TABLE grid_widgets_v4 (
            id INTEGER PRIMARY KEY,
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            kind INTEGER NOT NULL CHECK(kind BETWEEN 1 AND 8),
            media TEXT,
            width INTEGER NOT NULL DEFAULT 1 CHECK(width BETWEEN 1 AND 4),
            height INTEGER NOT NULL DEFAULT 1 CHECK(height BETWEEN 1 AND 3),
            target TEXT,
            clock TEXT,
            analog_clock TEXT CHECK(analog_clock IS NULL OR kind = 7),
            play_time TEXT CHECK(play_time IS NULL OR kind = 3),
            CHECK((kind = 4) = (media IS NOT NULL)),
            CHECK((kind IN (5, 6)) = (target IS NOT NULL)),
            CHECK(kind = 1 OR clock IS NULL)
        );
        INSERT INTO grid_widgets_v4(id, profile_id, kind, media, width, height, target, clock, analog_clock, play_time)
            SELECT id, profile_id, kind, media, width, height, target, clock, analog_clock, play_time FROM grid_widgets;
        CREATE TABLE grid_cells_v6 (
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            slot INTEGER NOT NULL CHECK(slot BETWEEN 0 AND 999999),
            game_id INTEGER REFERENCES games(id) ON DELETE CASCADE,
            folder_id INTEGER REFERENCES grid_folders(id) ON DELETE CASCADE,
            widget_id INTEGER REFERENCES grid_widgets_v4(id) ON DELETE CASCADE,
            PRIMARY KEY(profile_id, slot),
            UNIQUE(profile_id, game_id),
            UNIQUE(profile_id, folder_id),
            UNIQUE(profile_id, widget_id),
            CHECK((game_id IS NOT NULL) + (folder_id IS NOT NULL) + (widget_id IS NOT NULL) = 1)
        );
        INSERT INTO grid_cells_v6 SELECT profile_id, slot, game_id, folder_id, widget_id FROM grid_cells;
        DROP TABLE grid_cells;
        DROP TABLE grid_widgets;
        ALTER TABLE grid_widgets_v4 RENAME TO grid_widgets;
        ALTER TABLE grid_cells_v6 RENAME TO grid_cells;
        CREATE INDEX grid_widgets_profile ON grid_widgets(profile_id);
        CREATE INDEX grid_cells_game ON grid_cells(game_id);
        CREATE INDEX grid_cells_folder ON grid_cells(folder_id);
        CREATE INDEX grid_cells_widget ON grid_cells(widget_id);
        """,
        // 2026-12-17: decorations go only on the bookcase's base; posters on the wall move to it.
        """
        UPDATE shelf_decorations SET place = 0, x = max(x, 0) WHERE place <> 0;
        """,
        // 2026-12-17: an image decoration has a finish (plain, die-cut sticker or framed print); the existing ones stay plain.
        """
        ALTER TABLE shelf_decorations ADD COLUMN finish INTEGER NOT NULL DEFAULT 0 CHECK(finish BETWEEN 0 AND 2);
        """,
        // 2026-12-17: clocks have a model and face (JSON, ShelfClock) and only go where the model makes sense; a desk clock
        // stands on top of the bookcase (place 2). The clocks placed before become alarm clocks there.
        """
        CREATE TABLE shelf_decorations_clocks (
            id INTEGER PRIMARY KEY,
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            kind INTEGER NOT NULL CHECK(kind BETWEEN 1 AND 4),
            media TEXT,
            x REAL NOT NULL CHECK(x BETWEEN -2000 AND 100000),
            y REAL NOT NULL CHECK(y BETWEEN 0 AND 1),
            scale REAL NOT NULL CHECK(scale BETWEEN 0.25 AND 4),
            rotation REAL NOT NULL CHECK(rotation BETWEEN -180 AND 180),
            place INTEGER NOT NULL DEFAULT 0 CHECK(place IN (0, 1, 2)),
            finish INTEGER NOT NULL DEFAULT 0 CHECK(finish BETWEEN 0 AND 2),
            clock TEXT CHECK(clock IS NULL OR length(clock) <= 65536),
            CHECK((kind = 4) = (media IS NOT NULL)),
            CHECK((kind = 1) = (clock IS NOT NULL)),
            CHECK(place = 1 OR x >= 0)
        );
        INSERT INTO shelf_decorations_clocks(id, profile_id, kind, media, x, y, scale, rotation, place, finish, clock)
            SELECT id, profile_id, kind, media, CASE WHEN kind = 1 THEN max(x, 0) ELSE x END, y, scale,
                CASE WHEN kind = 1 THEN 0 ELSE rotation END, CASE WHEN kind = 1 THEN 2 ELSE place END, finish,
                CASE WHEN kind = 1 THEN '{"Model":0}' ELSE NULL END
            FROM shelf_decorations;
        DROP TABLE shelf_decorations;
        ALTER TABLE shelf_decorations_clocks RENAME TO shelf_decorations;
        """,
        // 2026-12-17: the last game and the time played have a look (JSON, ShelfWidgetLook): a brass plaque on the base, the
        // game's case on a stand, counters on top of the bookcase or a newspaper on the wall. Those on the wall go back to
        // the base as plaques, the only one of their places the existing ones can have.
        """
        ALTER TABLE shelf_decorations ADD COLUMN look TEXT CHECK(look IS NULL OR length(look) <= 65536);
        UPDATE shelf_decorations SET place = 0, x = max(x, 0) WHERE kind IN (2, 3) AND place <> 0;
        """,
        // 2026-12-17: a game's focus music can be a YouTube song played without downloading it.
        """
        CREATE TABLE game_theme_streams (
            game_id INTEGER PRIMARY KEY REFERENCES games(id) ON DELETE CASCADE,
            video_id TEXT NOT NULL CHECK(length(video_id) BETWEEN 6 AND 20),
            title TEXT NOT NULL CHECK(length(title) <= 300),
            source TEXT NOT NULL CHECK(length(source) <= 1000),
            album TEXT NOT NULL CHECK(length(album) <= 300),
            added INTEGER NOT NULL
        );
        """,
        // 2026-12-18 (instrucción del usuario): PC games show as a DVD case by default (2), or as a big box (1) or a digital
        // booklet (0) when Settings says so. A stored booklet was the former default and cannot be told from a choice, so
        // it gives way to the new default; a stored big box was chosen and stays.
        """
        CREATE TABLE physical_preferences_new (
            id INTEGER PRIMARY KEY CHECK (id = 1),
            pc_format INTEGER NOT NULL DEFAULT 2 CHECK (pc_format IN (0, 1, 2))
        );
        INSERT INTO physical_preferences_new(id, pc_format) SELECT id, pc_format FROM physical_preferences WHERE pc_format = 1;
        DROP TABLE physical_preferences;
        ALTER TABLE physical_preferences_new RENAME TO physical_preferences;
        """,
        // 2026-12-18: the record search (vinyl photos from catalogues, shops and the web): its settings as JSON, and the
        // requests made each month to paid services. The shops and the paid service were removed the same day, so the
        // second table is no longer used (a migration is never rewritten).
        """
        CREATE TABLE vinyl_search_settings (
            id INTEGER PRIMARY KEY CHECK(id = 1),
            settings TEXT NOT NULL CHECK(length(settings) <= 65536)
        );
        CREATE TABLE vinyl_search_usage (
            month TEXT NOT NULL CHECK(length(month) = 7),
            provider TEXT NOT NULL CHECK(length(provider) BETWEEN 1 AND 40),
            requests INTEGER NOT NULL CHECK(requests >= 0),
            PRIMARY KEY(month, provider)
        );
        """,
        // 2026-12-20: the design of the last game, random game, image, application and music widgets, as JSON.
        """
        ALTER TABLE grid_widgets ADD COLUMN look TEXT CHECK(look IS NULL OR length(look) <= 8192);
        """,
        """
        ALTER TABLE profiles ADD COLUMN interface_set INTEGER CHECK(interface_set BETWEEN 1 AND 15);
        ALTER TABLE profiles ADD COLUMN interface_startup INTEGER CHECK(interface_startup IN (1, 2, 4, 8));
        ALTER TABLE profiles ADD COLUMN panel_tutorial INTEGER NOT NULL DEFAULT 0 CHECK(panel_tutorial IN (0, 1));
        UPDATE profiles SET interface_set=15, interface_startup=startup WHERE interfaces=7;
        CREATE TABLE panel_preferences (
            profile_id INTEGER PRIMARY KEY REFERENCES profiles(id) ON DELETE CASCADE,
            settings TEXT NOT NULL
        );
        """,
        // 2026-12-24: the fifth interface. Its own columns, as the first ones only accept the interfaces of their day.
        """
        ALTER TABLE profiles ADD COLUMN interface_all INTEGER CHECK(interface_all BETWEEN 1 AND 1023);
        ALTER TABLE profiles ADD COLUMN interface_first INTEGER CHECK(interface_first BETWEEN 1 AND 512);
        ALTER TABLE profiles ADD COLUMN wii_tutorial INTEGER NOT NULL DEFAULT 0 CHECK(wii_tutorial IN (0, 1));
        UPDATE profiles SET interface_all=31, interface_first=coalesce(interface_startup, startup) WHERE interface_set=15;
        CREATE TABLE wii_preferences (
            profile_id INTEGER PRIMARY KEY REFERENCES profiles(id) ON DELETE CASCADE,
            settings TEXT NOT NULL,
            channels TEXT NOT NULL DEFAULT '[]'
        );
        CREATE TABLE wii_channels (
            game_id INTEGER NOT NULL REFERENCES games(id) ON DELETE CASCADE,
            part INTEGER NOT NULL CHECK(part IN (1, 2)),
            media TEXT,
            provider TEXT NOT NULL DEFAULT '',
            look TEXT NOT NULL CHECK(length(look) <= 4096),
            PRIMARY KEY(game_id, part)
        );
        CREATE TABLE wii_notes (
            id INTEGER PRIMARY KEY,
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            day TEXT NOT NULL CHECK(length(day) = 10),
            text TEXT NOT NULL CHECK(length(text) BETWEEN 1 AND 500)
        );
        CREATE INDEX wii_notes_day ON wii_notes(profile_id, day);
        """,
        // 2026-12-25: the sixth interface; who had all of them has this one too.
        """
        ALTER TABLE profiles ADD COLUMN spiral_tutorial INTEGER NOT NULL DEFAULT 0 CHECK(spiral_tutorial IN (0, 1));
        UPDATE profiles SET interface_all=63 WHERE interface_all=31;
        CREATE TABLE spiral_preferences (
            profile_id INTEGER PRIMARY KEY REFERENCES profiles(id) ON DELETE CASCADE,
            settings TEXT NOT NULL
        );
        """,
        // 2026-12-25: six more after as many consoles, which no longer fit in the columns before. One table for all of them.
        """
        ALTER TABLE profiles ADD COLUMN interface_every INTEGER CHECK(interface_every > 0);
        ALTER TABLE profiles ADD COLUMN interface_lead INTEGER CHECK(interface_lead > 0);
        UPDATE profiles SET interface_every=4095, interface_lead=coalesce(interface_first, interface_startup, startup) WHERE interface_all=63;
        CREATE TABLE console_preferences (
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            interface INTEGER NOT NULL,
            settings TEXT NOT NULL CHECK(length(settings) <= 4096),
            PRIMARY KEY(profile_id, interface)
        );
        CREATE TABLE console_tutorials (
            profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
            interface INTEGER NOT NULL,
            PRIMARY KEY(profile_id, interface)
        );
        """,
        // 2026-12-25: the start animations of the consoles, on for everyone until they are switched off.
        "ALTER TABLE profiles ADD COLUMN intros INTEGER NOT NULL DEFAULT 1 CHECK(intros IN (0, 1));"
    ];

    private readonly string _connectionString;
    internal string FilePath { get; }
    internal static int SchemaVersion => Migrations.Length;

    public LauncherDatabase(string path)
    {
        string absolutePath = FilePath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(absolutePath)!);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = absolutePath,
            ForeignKeys = true,
            Pooling = false
        }.ToString();

        using var connection = Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        Migrate(connection, transaction);
        transaction.Commit();
        Profiles = new ProfileStore(this);
        Library = new LibraryStore(this);
        Preferences = new LauncherPreferences(this);
        Resources = new ResourceStore(this);
        Presentation = new PresentationCache(this);
        Downloads = new ResourceDownloads(this);
        ArtworkPrefetch = new ArtworkPrefetch(this);
        Metadata = new MetadataStore(this);
        Steam = new SteamLibrary(this);
        Epic = new EpicLibrary(this);
        Sessions = new GameSessions(this);
        Emulators = new EmulatorStore(this);
        Collections = new GameCollections(this);
        GridLayouts = new GridLayouts(this);
        GridMedia = new GridMedia(this);
        PhysicalFormats = new PhysicalFormats(this);
        UserCollections = new UserCollections(this);
        Shelves = new ShelfStore(this);
        Xmb = new XmbStore(this);
        Panel = new PanelStore(this);
        Wii = new WiiStore(this);
        Spiral = new SpiralStore(this);
        Consoles = new ConsoleStore(this);
        Providers = new ArtworkProviderSettings(this);
        Credentials = new ProviderCredentials(Path.GetDirectoryName(FilePath)!);
        VinylSearch = new VinylSearchStore(this);
        LaunchBox = new LaunchBoxIndex(Path.GetDirectoryName(FilePath)!);
        Music = new MusicStore(this);
        Videos = new GameVideoStore(this);
        Themes = new GameThemeStore(this);
        Apps = new ExternalAppStore(this);
        Packages = new PackageStore(this);
        Shortcuts = new ShortcutStore(this);
        Backups = new LauncherBackups(this);
    }

    public ProfileStore Profiles { get; }
    public LibraryStore Library { get; }
    public LauncherPreferences Preferences { get; }
    public LauncherBackups Backups { get; }
    public ResourceStore Resources { get; }
    public PresentationCache Presentation { get; }
    public ResourceDownloads Downloads { get; }
    /// <summary>«Descarga anticipada»: looks by itself for the images the games lack.</summary>
    public ArtworkPrefetch ArtworkPrefetch { get; }
    public MetadataStore Metadata { get; }
    public SteamLibrary Steam { get; }
    public EpicLibrary Epic { get; }
    public GameSessions Sessions { get; }
    public EmulatorStore Emulators { get; }
    public GameCollections Collections { get; }
    public GridLayouts GridLayouts { get; }
    public GridMedia GridMedia { get; }
    public PhysicalFormats PhysicalFormats { get; }
    public UserCollections UserCollections { get; }
    public ShelfStore Shelves { get; }
    /// <summary>The order and switch of the artwork providers (R7).</summary>
    public ArtworkProviderSettings Providers { get; }
    /// <summary>The settings and monthly budget of the record search.</summary>
    public VinylSearchStore VinylSearch { get; }
    /// <summary>The user's provider keys, encrypted with DPAPI outside the database (R7).</summary>
    public ProviderCredentials Credentials { get; }

    /// <summary>The local copy of the LaunchBox Games Database (R7), in the cache, outside the backups.</summary>
    public LaunchBoxIndex LaunchBox { get; }
    public XmbStore Xmb { get; }
    public PanelStore Panel { get; }
    public WiiStore Wii { get; }
    public SpiralStore Spiral { get; }
    public ConsoleStore Consoles { get; }
    public MusicStore Music { get; }
    public GameVideoStore Videos { get; }
    public GameThemeStore Themes { get; }
    public ExternalAppStore Apps { get; }
    public PackageStore Packages { get; }
    public ShortcutStore Shortcuts { get; }

    internal static void Migrate(SqliteConnection connection, SqliteTransaction transaction, int? targetVersion = null)
    {
        int target = targetVersion ?? SchemaVersion;
        using var version = new SqliteCommand("PRAGMA user_version;", connection, transaction);
        long currentVersion = (long)version.ExecuteScalar()!;
        if (currentVersion < 0 || currentVersion > target || target > SchemaVersion)
            throw new UnsupportedSchemaException();
        for (int index = (int)currentVersion; index < target; index++)
        {
            using var migration = new SqliteCommand(Migrations[index] + $"\nPRAGMA user_version = {index + 1};", connection, transaction);
            migration.ExecuteNonQuery();
        }

        if (currentVersion < 3 && target >= 3)
        {
            using var appId = new SqliteCommand($"PRAGMA application_id = {ApplicationId};", connection, transaction);
            appId.ExecuteNonQuery();
        }
    }

    internal SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        try
        {
            connection.Open();
            // SQLite waits for another connection's lock instead of failing at once. The retries of Microsoft.Data.Sqlite
            // do not cover a commit made while a statement is reset (INSERT … RETURNING outside a transaction), which
            // failed with "database is locked" while the Grid loaded artwork on worker threads (R3).
            using (var busy = new SqliteCommand("PRAGMA busy_timeout = 5000;", connection))
                busy.ExecuteNonQuery();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }
}

public sealed class UnsupportedSchemaException : Exception;
