import {modeEnumToString} from "../../utils/beatmap-things.js";
import ModSelector from "../Inputs/ModSelector.jsx";
import CountrySelector from "../Inputs/CountrySelector.jsx";
import {useMemo, useState} from "react";
import {allMods} from "../../utils/score-things.js";
import CollapseUncollapseButton from "../Inputs/CollapseUncollapseButton.jsx";

function Filters({filters, setFilters, isRanking, countries}) {
    const [collapsed, setCollapsed] = useState(true);
    const possibleFilters = Object.keys(filters);
    let allModData = [];
    for (const key of Object.keys(allMods)) {
        allModData = allModData.concat(allMods[key]);
    }
    
    let possibleIncludeMods, possibleExcludeMods, currentDate;
    
    if (possibleFilters.includes('includeMods')) {
        possibleIncludeMods = useMemo(() => {
            let arr = [];
            const matchingMods = possibleFilters.includes('modes') 
                ? allModData.filter(m => filters.modes.some(mode => mode.enabled && m.modes.includes(mode.value)))
                : allModData.filter(m => m.modes.includes(3));
            matchingMods.forEach(m => {
                if (!filters.excludeMods.includes(m.acronym)) {
                    arr.push(m.acronym);
                }
            });
            return arr;
        }, [filters]);

        possibleExcludeMods = useMemo(() => {
            let arr = [];
            const matchingMods = possibleFilters.includes('modes')
                ? allModData.filter(m => filters.modes.some(mode => mode.enabled && m.modes.includes(mode.value)))
                : allModData.filter(m => m.modes.includes(3));
            matchingMods.forEach(m => {
                if (!filters.includeMods.includes(m.acronym)) {
                    arr.push(m.acronym);
                }
            });
            return arr;
        }, [filters]);
    }
    
    if (possibleFilters.includes('dateRange')) {
        currentDate = new Date().toISOString().split("T")[0];
    }
    
    return (<>
        <CollapseUncollapseButton isCollapsed={collapsed} onCollapseUncollapse={() => setCollapsed(!collapsed)} entityName="filters"/>
        <div className={`options-wrapper ${collapsed? "collapsed" : ""}`}>
            <table className="options">
                <tbody>
                {possibleFilters.includes('modes') ? (
                    <tr>
                        <td>Modes:</td>
                        <td>
                            <div className="filter-container">
                                {filters.modes.map((mode, index) => (
                                    <div className={`mode-icon-wrapper ${mode.enabled ? "enabled" : "disabled"}`} key={index}>
                                        <div className={`mode-icon mode-${modeEnumToString(index)}`} onClick={() => {
                                            let allFilters = {...filters, modes: filters.modes.map((m, i) => {
                                                    if (i === index) {
                                                        m.enabled = !m.enabled;
                                                    }
                                                    return m;
                                                })};
                                            
                                            if (possibleFilters.includes('includeMods')) {
                                                let legitMods = [];
                                                const matchingMods = allModData.filter(m => filters.modes.some(mode => mode.enabled && m.modes.includes(mode.value)));
                                                matchingMods.forEach(m => {
                                                    legitMods.push(m.acronym);
                                                });
                                                const newIncludeMods = filters.includeMods.filter(m => legitMods.includes(m));
                                                const newExcludeMods = filters.excludeMods.filter(m => legitMods.includes(m));
                                                allFilters = {
                                                    ...allFilters,
                                                    includeMods: newIncludeMods,
                                                    excludeMods: newExcludeMods
                                                };
                                            }
                                            setFilters(allFilters);
                                        }}></div>
                                    </div>
                                ))}
                                <input name="excludeConverts" id="excludeConverts" type="checkbox" checked={filters.excludeConverts} onClick={() => {
                                    const newFilters = {...filters, excludeConverts: !filters.excludeConverts}
                                    setFilters(newFilters);
                                }}/>
                                <label htmlFor="excludeConverts">Exclude converts</label>
                            </div>
                        </td>
                    </tr>
                ) : (
                    <tr>
                        <td>Exclude converts:</td>
                        <td>
                            <input name="includeConverts" id="excludeConverts" type="checkbox" checked={filters.excludeConverts} onClick={() => {
                                const newFilters = {...filters, excludeConverts: !filters.excludeConverts}
                                setFilters(newFilters);
                            }}/>
                        </td>
                    </tr>
                )}
                {possibleFilters.includes('rankRange') && (
                    <tr>
                        <td>Rank:</td>
                        <td>
                            <div className="filter-container">
                                <label htmlFor="rankMin">From: <input id="rankMin" name="rankMin" type="number" step={1}
                                                                      min={1} max={100} value={filters.rankRange.min ?? ''} onChange={(e) => {
                                    const allFilters = {...filters,
                                        rankRange: {...filters.rankRange, min: e.target.value === '' ? null : e.target.value}};
                                    setFilters(allFilters);
                                }}/>
                                </label>
                                <label htmlFor="rankMax">to: <input id="rankMax" name="rankMax" type="number" step={1}
                                                                    min={1} max={100} value={filters.rankRange.max ?? ''} onChange={(e) => {
                                    const allFilters = {...filters,
                                        rankRange: {...filters.rankRange, max: e.target.value === '' ? null : e.target.value}};
                                    setFilters(allFilters);
                                }}/>
                                </label>
                            </div>
                        </td>
                    </tr>  
                )}
                {possibleFilters.includes('starRange') && (
                    <tr>
                        <td>Star rating:</td>
                        <td>
                            <div className="filter-container">
                                <label htmlFor="starMin">From: <input id="starMin" name="starMin" type="number"
                                                                      step={0.1} min={0} max={20} value={filters.starRange.min}
                                                                      onChange={(e) => {
                                                                          const allFilters = {...filters,
                                                                              starRange: {...filters.starRange, min: e.target.value === '' ? null : e.target.value}};
                                                                          setFilters(allFilters);
                                                                      }}/>
                                </label>
                                <label htmlFor="starMax">to: <input id="starMax" name="starMax" type="number"
                                                                    step={0.1} min={0} max={20} value={filters.starRange.max}
                                                                    onChange={(e) => {
                                                                        const allFilters = {...filters,
                                                                            starRange: {...filters.starRange, max: e.target.value === '' ? null : e.target.value}};
                                                                        setFilters(allFilters);
                                                                    }}/>
                                </label>
                            </div>
                        </td>
                    </tr>
                )}
                {possibleFilters.includes('ppRange') && (
                    <tr>
                        <td>PP:</td>
                        <td>
                            <div className="filter-container">
                                <label htmlFor="ppMin">From: <input id="ppMin" name="ppMin" type="number" step={1}
                                                                    min={1} max={3000} value={filters.ppRange.min} onChange={(e) => {
                                    const allFilters = {...filters,
                                        ppRange: {...filters.ppRange, min: e.target.value === '' ? null : e.target.value}};
                                    setFilters(allFilters);
                                }}/>
                                </label>
                                <label htmlFor="ppMax">to: <input id="ppMax" name="ppMax" type="number" step={1}
                                                                  min={1} max={3000} value={filters.ppRange.max} onChange={(e) => {
                                    const allFilters = {...filters,
                                        ppRange: {...filters.ppRange, max: e.target.value === '' ? null : e.target.value}};
                                    setFilters(allFilters);
                                }}/>
                                </label>
                            </div>
                        </td>
                    </tr>
                )}
                {possibleFilters.includes('accRange') && (
                    <tr>
                        <td>Accuracy:</td>
                        <td>
                            <div className="filter-container">
                                <label htmlFor="accMin">From: <input id="accMin" name="accMin" type="number" step={0.01}
                                                                     min={1} max={100} value={filters.accRange.min} onChange={(e) => {
                                    const allFilters = {...filters,
                                        accRange: {...filters.accRange, min: e.target.value === '' ? null : e.target.value}};
                                    setFilters(allFilters);
                                }}/>
                                </label>
                                <label htmlFor="accMax">to: <input id="accMax" name="accMax" type="number" step={0.01}
                                                                   min={1} max={100} value={filters.accRange.max} onChange={(e) => {
                                    const allFilters = {...filters,
                                        accRange: {...filters.accRange, max: e.target.value === '' ? null : e.target.value}};
                                    setFilters(allFilters);
                                }}/>
                                </label>
                            </div>
                        </td>
                    </tr>
                )}
                {possibleFilters.includes('rateRange') && (
                    <tr>
                        <td>Speed:</td>
                        <td>
                            <div className="filter-container">
                                <label htmlFor="rateMin">From: <input id="rateMin" name="rateMin" type="number" step={0.05}
                                                                      min={0.1} max={2} value={filters.rateRange.min} onChange={(e) => {
                                    const allFilters = {...filters,
                                        rateRange: {...filters.rateRange, min: e.target.value === '' ? null : e.target.value}};
                                    setFilters(allFilters);
                                }}/>
                                </label>
                                <label htmlFor="rateMax">to: <input id="rateMax" name="rateMax" type="number" step={0.05}
                                                                    min={0.1} max={2} value={filters.rateRange.max} onChange={(e) => {
                                    const allFilters = {...filters,
                                        rateRange: {...filters.rateRange, max: e.target.value === '' ? null : e.target.value}};
                                    setFilters(allFilters);
                                }}/>
                                </label>
                            </div>
                        </td>
                    </tr>
                )}
                {possibleFilters.includes('dateRange') && (
                    <tr>
                        <td>Date:</td>
                        <td>
                            <div className="filter-container">
                                <label htmlFor="dateStart">From: <input id="dateStart" name="dateStart" type="date"
                                                                        value={filters.dateRange.min} max={currentDate} onChange={(e) => {
                                    const allFilters = {...filters,
                                        dateRange: {...filters.dateRange, min: e.target.value === '' ? null : e.target.value}};
                                    setFilters(allFilters);
                                }}/>
                                </label>
                                <label htmlFor="dateEnd">to: <input id="dateEnd" name="dateEnd" type="date"
                                                                    value={filters.dateRange.max} max={currentDate} onChange={(e) => {
                                    const allFilters = {...filters,
                                        dateRange: {...filters.dateRange, max: e.target.value === '' ? null : e.target.value}};
                                    setFilters(allFilters);
                                }}/>
                                </label>
                            </div>
                        </td>
                    </tr>
                )}
                {possibleFilters.includes('rankedDateRange') && (
                    <tr>
                        <td>Ranked date:</td>
                        <td>
                            <div className="filter-container">
                                <label htmlFor="rankedDateStart">From: <input id="rankedDateStart" name="rankedDateStart" type="date"
                                                                        value={filters.rankedDateRange.min} max={currentDate} onChange={(e) => {
                                    const allFilters = {...filters,
                                        rankedDateRange: {...filters.rankedDateRange, min: e.target.value === '' ? null : e.target.value}};
                                    setFilters(allFilters);
                                }}/>
                                </label>
                                <label htmlFor="rankedDateEnd">to: <input id="rankedDateEnd" name="rankedDateEnd" type="date"
                                                                    value={filters.rankedDateRange.max} max={currentDate} onChange={(e) => {
                                    const allFilters = {...filters,
                                        rankedDateRange: {...filters.rankedDateRange, max: e.target.value === '' ? null : e.target.value}};
                                    setFilters(allFilters);
                                }}/>
                                </label>
                            </div>
                        </td>
                    </tr>
                )}
                {possibleFilters.includes('includeMods') && (
                    <>
                        <tr>
                            <td>Include mods:</td>
                            <td>
                                <div className="filter-container">
                                    <ModSelector availableMods={possibleIncludeMods} excludeMode={false} filters={filters} setFilters={setFilters}/>
                                </div>
                            </td>
                        </tr>
                        <tr>
                            <td>Exclude mods:</td>
                            <td>
                                <div className="filter-container">
                                    <ModSelector availableMods={possibleExcludeMods} excludeMode={true} filters={filters} setFilters={setFilters}/>
                                </div>
                            </td>
                        </tr>
                    </>
                )}
                {possibleFilters.includes('country') && (
                    <tr>
                        <td>Country:</td>
                        <td>
                            <div className="filter-container">
                                <CountrySelector filters={filters} setFilters={setFilters} countries={countries}/>
                            </div>
                        </td>
                    </tr>
                )}
                {possibleFilters.includes('beatmapStatus') && (
                    <tr>
                        <td>Beatmap status:</td>
                        <td>
                            <div className="filter-container">
                                <select name="scores-status" id="scores-status" value={filters.beatmapStatus} onChange={(e) => {
                                    const allFilters = {...filters, beatmapStatus: e.target.value};
                                    setFilters(allFilters);
                                }}>
                                    <option value="all">All</option>
                                    <option value="1">Ranked and approved</option>
                                    <option value="2">Approved</option>
                                    <option value="4">Loved</option>
                                </select>
                            </div>
                        </td>
                    </tr>
                )}
                {possibleFilters.includes('sortBy') && (
                    <tr>
                        <td>Sort:</td>
                        <td>
                            <div className="filter-container">
                                <select name="scores-sort" id="scores-sort" value={filters.sortBy} onChange={(e) => {
                                    const allFilters = {...filters, sortBy: e.target.value};
                                    setFilters(allFilters);
                                }}>
                                    <option value="pp">PP</option>
                                    <option value="rank">Rank</option>
                                    <option value="stars">Stars</option>
                                    <option value="accuracy">Accuracy</option>
                                    <option value="combo">Combo</option>
                                    <option value="totalScore">Standardized score</option>
                                    <option value="classicTotalScore">Classic score</option>
                                    <option value="date">Date and time set</option>
                                </select>
                                <span className="sort-thingy" onClick={() => {
                                    const allFilters = {...filters, sortDir: filters.sortDir === "asc" ? "desc" : "asc"};
                                    setFilters(allFilters);
                                }}>
                        {filters.sortDir === "asc" ? "↑" : "↓"}
                        </span>
                            </div>
                        </td>
                    </tr>
                )}
                <tr>
                    <td>Count:</td>
                    <td>
                        <select name="scores-amount" id="scores-amount" value={filters.amount} onChange={(e) => {
                            const allFilters = {...filters, amount: e.target.value};
                            setFilters(allFilters);
                        }}>
                            {isRanking ? (<>
                                    <option value="10">10</option>
                                    <option value="25">25</option>
                                    <option value="50">50</option>
                                </>) 
                                : (<>
                                    <option value="10">10</option>
                                    <option value="25">25</option>
                                    <option value="50">50</option>
                                    <option value="100">100</option>
                                </>)}
                        </select>
                    </td>
                </tr>
                </tbody>
            </table>
        </div>
    </>)
}

export default Filters;