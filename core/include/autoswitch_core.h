#pragma once

#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

typedef struct AutoSwitchEngine AutoSwitchEngine;

AutoSwitchEngine *autoswitch_engine_new(void);
void autoswitch_engine_free(AutoSwitchEngine *engine);
void autoswitch_engine_set_enabled(AutoSwitchEngine *engine, int enabled);
void autoswitch_engine_set_sensitivity(AutoSwitchEngine *engine, int sensitivity);
/* layout: 0 = English, 1 = Hebrew */
void autoswitch_engine_set_layout(AutoSwitchEngine *engine, int layout);
void autoswitch_engine_reset(AutoSwitchEngine *engine);

/* Returned strings are JSON and must be freed with autoswitch_string_free. */
char *autoswitch_engine_on_char(AutoSwitchEngine *engine, const char *utf8);
char *autoswitch_engine_on_backspace(AutoSwitchEngine *engine);
char *autoswitch_engine_convert_last(AutoSwitchEngine *engine);
char *autoswitch_convert_selection(const char *text, int layout);
char *autoswitch_map_text(const char *text, int from_layout);
void autoswitch_string_free(char *s);

#ifdef __cplusplus
}
#endif
