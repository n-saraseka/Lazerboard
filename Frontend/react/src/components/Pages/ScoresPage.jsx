import ScoresGrid from '../Scores/ScoresGrid';
import ScoresTable from '../Scores/ScoresTable';
import Filters from '../Filters/Filters';
import {useState, useMemo, useEffect, useCallback, useContext} from "react";
import Pagination from "../Misc/Pagination.jsx";
import {dateStringFromDatetime} from "../../utils/datetime-things.js";
import Error from "../Misc/Error.jsx";
import Loader from "../Misc/Loader.jsx";
import {createScoreQueryCommand} from "../../utils/score-things.js";
import {debounce} from "../../utils/server-things.js";
import {PreferencesContext} from "../Preferences/PreferencesContext.jsx";
import TimedOut from "../Misc/TimedOut.jsx";

function ScoresPage({countries}) {
    const currentDate = new Date().toISOString().split("T")[0];
    const { preferences, setPreferences } = useContext(PreferencesContext);
    const globalPreferences = useMemo(() => preferences.globalPreferences ?? {
        modes: Array(4).fill(0).map((m, i) => {
            return { value: i, enabled: true };
        }),
        excludeConverts: true,
        amount: 25
    }, [preferences.globalPreferences]);
    const viewPreference = useMemo(() => preferences.view ?? globalPreferences.view ?? 'cards', [preferences.view]);

    const [filters, setFilters] = useState({
        modes: globalPreferences.modes,
        excludeConverts: globalPreferences.excludeConverts,
        dateRange: {min: null, max: null},
        rankedDateRange: {min: null, max: null},
        rankRange: {min: null, max: null},
        ppRange: {min: null, max: null},
        accRange: {min: null, max: null},
        rateRange: {min: null, max: null},
        country: null,
        sortBy: 'pp',
        sortDir: 'desc',
        amount: globalPreferences.amount,
        beatmapStatus: 'all',
    });
    
    useEffect(() => setPreferences({...preferences, 
            globalPreferences: {...globalPreferences,
                modes: filters.modes, 
                excludeConverts: filters.excludeConverts, 
                amount: filters.amount}
    }), [filters]);
    
    const [currentPage, setCurrentPage] = useState(1);
    const [morePagesAvailable, setMorePagesAvailable] = useState(false);
    const [allScores, setAllScores] = useState([]);
    const [isLoading, setIsLoading] = useState(false);
    const [isError, setIsError] = useState(false);
    const [isTimeout, setIsTimeout] = useState(false);
    
    const [dateRangeString, setDateRangeString] = useState(" from today");

    const getScores = useCallback(async (filterOptions, pageNumber = 1) => {
        setIsLoading(true);
        setIsError(false);
        setIsTimeout(false);

        if (filterOptions.dateRange.min === null && filterOptions.dateRange.max === null) {
            setDateRangeString(' from today');
        }
        else {
            let tempString = ' from ';
            const dateStrings = [];
            [filterOptions.dateRange.min, filterOptions.dateRange.max].forEach((dateFilter) => {
                dateStrings.push((dateFilter === null || dateFilter === currentDate)  ? 'today' : dateStringFromDatetime(dateFilter));
            });
            tempString += dateStrings[0] === dateStrings[1] ? dateStrings[0] : 'between ' + dateStrings.join(' and ');
            setDateRangeString(tempString);
        }

        const command = createScoreQueryCommand(filterOptions);

        const params = new URLSearchParams();
        params.append("amount", filterOptions.amount.toString());
        params.append("page", pageNumber.toString());

        setIsLoading(true);

        try {
            const response = await fetch(`/api/scores?` + params.toString(), {
                method: "POST",
                body: JSON.stringify(command),
                headers: {
                    "Content-Type": "application/json",
                    "Accept": "application/json"
                },
            });

            if (response.ok) {
                const json = await response.json();
                const scores = json.scores;
                setAllScores(scores);

                if (pageNumber !== currentPage) {
                    if (scores.length === 0) {
                        setCurrentPage(currentPage + 1);
                    }
                    else {
                        setCurrentPage(pageNumber);
                    }
                }

                setMorePagesAvailable(json.moreAvailable);
            }
            else {
                setCurrentPage(1);
                setMorePagesAvailable(false);
                if ([408, 524].includes(response.status)) {
                    setIsTimeout(true);
                }
                else {
                    setIsError(true);
                }
            }
        }
        catch (error) {
            setCurrentPage(1);
            setMorePagesAvailable(false);
            setIsError(true);
        }

        setIsLoading(false);
    }, [currentPage])

    useEffect( () => {
        getScores(filters);
    }, []);

    const debouncedGetScores = useMemo(
        () => debounce(getScores, 300),
        [currentPage]
    );
    
    return (<>
        <h1 className="section-header">Filter scores:</h1>
        <div className="component-container">
            <Filters filters={filters} setFilters={setFilters} isRanking={false} countries={countries}/>
        </div>
        <button className="calc-button" disabled={isLoading}
                onClick={() => debouncedGetScores(filters, 1)}>
            Get scores
        </button>
        <h1 className="section-header">{ allScores.length === 0 ? 'No scores to show...' : `All scores${dateRangeString}:` }</h1>
        <div className="component-container">
            {isError
                ? (<Error/>)
                : isTimeout
                    ? (<TimedOut/>)
                    : (isLoading
                        ? (<Loader/>)
                        : allScores.length > 0 && (viewPreference === 'cards'
                        ? <ScoresGrid scores={allScores}/>
                        : <ScoresTable scores={allScores}/>))}
        </div>
        {(allScores.length > 0 || currentPage > 1) &&
            (<Pagination page={currentPage}
                         moreAvailable={morePagesAvailable}
                         onPageChange={(newPage) => debouncedGetScores(filters, newPage)}/>)
        }
    </>)
}

export default ScoresPage;