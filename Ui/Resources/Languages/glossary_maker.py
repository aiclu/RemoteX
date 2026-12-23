#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""
Enhanced Language Manager with Google Translate support
"""


import csv
import os

from googletrans import Translator
from httpcore import SyncHTTPProxy

Use_proxy_for_google_translator = False
#Use_proxy_for_google_translator = True

def load_language_csv(csv_path):
    """Load a single language CSV file"""
    with open(csv_path, mode='r', encoding='utf-8-sig') as f:
        reader = csv.reader(f, delimiter=";")
        lines = list(reader)

    if len(lines) < 4:
        raise ValueError(f"Invalid language file format: {csv_path}")

    lang_data = {
        'key': lines[0][1] if len(lines[0]) > 1 else "",
        'language_code-ISO': lines[1][1] if len(lines[1]) > 1 else "",
        'language_code-google': lines[2][1] if len(lines[2]) > 1 else "",
        'language_name': lines[3][1] if len(lines[3]) > 1 else "",
        'translations': {}
    }

    # Extract translations
    for i in range(4, len(lines)):
        if len(lines[i]) >= 2:
            key = lines[i][0]
            translation = lines[i][1]
            lang_data['translations'][key] = translation

    return lang_data

def save_language_csv(csv_path, lang_data):
    """Save language data to CSV file"""
    with open(csv_path, 'w', encoding='utf-8', newline='') as f:
        writer = csv.writer(f, delimiter=";", lineterminator='\n')

        # Write header rows
        writer.writerow(['key', lang_data['key']])
        writer.writerow(['language_code-ISO', lang_data['language_code-ISO']])
        writer.writerow(['language_code-google', lang_data['language_code-google']])
        writer.writerow(['language_name', lang_data['language_name']])

        # Write translations
        for key, translation in lang_data['translations'].items():
            writer.writerow([key, translation])

def load_translation_cache(lang_code):
    """Load translation cache for a specific language"""
    cache_file = f"glossary_translated_by_google/{lang_code}_translated_by_google.csv"
    cache = {}

    if os.path.exists(cache_file):
        try:
            with open(cache_file, mode='r', encoding='utf-8') as f:
                reader = csv.reader(f, delimiter=";")
                lines = list(reader)

                # Skip header rows and process translations
                for i in range(4, len(lines)):
                    if len(lines[i]) >= 2:
                        key = lines[i][0]
                        translation = lines[i][1]
                        if translation:  # Only store non-empty translations
                            cache[key] = translation
        except Exception as e:
            print(f"Warning: Could not load translation cache {cache_file}: {e}")

    return cache

def save_translation_cache(lang_code, iso_code, google_code, language_name, cache):
    """Save translation cache for a specific language"""
    os.makedirs("glossary_translated_by_google", exist_ok=True)
    cache_file = f"glossary_translated_by_google/{lang_code}_translated_by_google.csv"

    try:
        with open(cache_file, 'w', encoding='utf-8', newline='') as f:
            writer = csv.writer(f, delimiter=";", lineterminator='\n')

            # Write header rows
            writer.writerow(['key', lang_code])
            writer.writerow(['language_code-ISO', iso_code])
            writer.writerow(['language_code-google', google_code])
            writer.writerow(['language_name', language_name])

            # Write translations
            for key, translation in cache.items():
                writer.writerow([key, translation])

        print(f"Saved translation cache: {cache_file}")
    except Exception as e:
        print(f"Error saving translation cache {cache_file}: {e}")

def translate_text(translator, text, target_lang_code):
    """Translate text using Google Translate API"""
    try:
        result = translator.translate(text, dest=target_lang_code)
        return result.text
    except:
        # If failed, you can add proxy configuration here if needed
        # For now, just return None
        return None

def update_translations():
    """Update glossary CSV files using the optional online translator."""
    if Use_proxy_for_google_translator:
        http_proxy = SyncHTTPProxy((b'http', b'127.0.0.1', 1080, b''))
        proxies = {'http': http_proxy, 'https': http_proxy}
        translator = Translator(proxies=proxies)
    else:
        translator = Translator()

    print("Enhanced Language Manager - Updating glossary CSV files...")
    print("=" * 50)

    glossary_dir = 'glossary'
    if not os.path.exists(glossary_dir):
        print(f"Error: {glossary_dir} directory not found!")
        return

    # Load English as reference
    english_file = os.path.join(glossary_dir, 'en-us.csv')
    if not os.path.exists(english_file):
        print(f"Error: English template not found: {english_file}")
        return

    english_data = load_language_csv(english_file)

    csv_files = [f for f in os.listdir(glossary_dir) if f.endswith('.csv')]
    if not csv_files:
        print(f"Error: No CSV files found in {glossary_dir}!")
        return

    for csv_file in csv_files:
        lang_code = csv_file[:-4]  # Remove .csv extension
        csv_path = os.path.join(glossary_dir, csv_file)

        try:
            # Load language data
            lang_data = load_language_csv(csv_path)
            print(f"Processing: {lang_code} ({lang_data['language_name']})")

            # Load translation cache
            translation_cache = load_translation_cache(lang_code)
            cache_updated = False
            lang_updated = False
            # Check for missing keys (use English as reference)
            for key, english_text in english_data['translations'].items():
                if key not in lang_data['translations']:
                    # Missing key, add it (empty translation to be filled manually)
                    lang_data['translations'][key] = ""
                    lang_updated = True
                    print(f"  Added missing key: {key}")

            # Only this explicitly invoked helper can send text for translation.
            if lang_code != 'en-us':
                for key, translation in lang_data['translations'].items():
                    if translation or not english_data['translations'].get(key):
                        continue
                    translated = translation_cache.get(key)
                    if not translated:
                        translated = translate_text(translator, english_data['translations'][key],
                                                    lang_data['language_code-google'])
                        if translated:
                            translation_cache[key] = translated
                            cache_updated = True
                    if translated:
                        lang_data['translations'][key] = translated
                        lang_updated = True

            # Save updated language file if changed
            if lang_updated:
                save_language_csv(csv_path, lang_data)
                print(f"  Updated language file: {csv_path}")
            # Save updated cache if changed
            if cache_updated:
                save_translation_cache(
                    lang_data['key'],
                    lang_data['language_code-ISO'],
                    lang_data['language_code-google'],
                    lang_data['language_name'],
                    translation_cache
                )

        except Exception as e:
            raise RuntimeError(f"Error processing {csv_file}: {e}") from e

if __name__ == '__main__':
    update_translations()
