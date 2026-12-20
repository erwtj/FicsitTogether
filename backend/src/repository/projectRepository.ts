import type {QueryConfig} from "pg";
import {pool} from "./database.js";
import {type ChartDataDTO} from "dtolib";

export type Project = {
    id: string;
    directoryId: string;
    name: string;
    description: string;
    public: boolean;
}

export type Chart = {
    chart: ChartDataDTO;
}

// project will refer to the project metadata (id, parent_directory, name, description), although chart is a part of the project table it has its own functions
// this is just to speed up queries, why query the big chart json when we don't use it

// Exception for create, which inits with an empty chart
export async function createProject(id: string, directoryId: string, name: string, description: string, chart: ChartDataDTO) {
    await pool.query(
        'INSERT INTO projects (id, parent_directory, name, description, chart) VALUES ($1, $2, $3, $4, $5)',
        [id, directoryId, name, description, chart]
    );
}

// One query, so the chart can't end up with the name and description of another save
export async function updateProject(id: string, name: string, description: string, chart: ChartDataDTO) {
    await pool.query({
        text: 'UPDATE projects SET chart = $1, name = $2, description = $3 WHERE id = $4',
        values: [chart, name, description, id],
        query_timeout: 30_000, // The next save waits for this one, so it must not hang on a dead connection
    } as QueryConfig);
}

export async function getProject(id: string) {
    const res = await pool.query<Project>(
        'SELECT id, parent_directory as "directoryId", name, description, public FROM projects WHERE id = $1',
        [id]
    );
    return res.rows[0] ?? undefined;
}

export async function getProjectChart(id: string) {
    const res = await pool.query<Chart>(
        'SELECT chart FROM projects WHERE id = $1',
        [id]
    );
    return res.rows[0]?.chart ?? undefined;
}

export async function getProjectsInDirectory(directoryId: string) {
    const res = await pool.query<Project>(
        'SELECT id, parent_directory as "directoryId", name, description, public FROM projects WHERE parent_directory = $1 ORDER BY created_at ASC, id ASC',
        [directoryId]
    );
    return res.rows;
}

export async function getChartsRecursive(directoryId: string): Promise<ChartDataDTO[]> {
    const res = await pool.query<Chart>(`
        WITH RECURSIVE subdirs(id) AS (
            SELECT id FROM directories WHERE id = $1
            UNION ALL
            SELECT d.id FROM directories d INNER JOIN subdirs sd ON d.parent_directory = sd.id
        )
        SELECT p.chart
        FROM projects p
        WHERE p.parent_directory IN (SELECT id FROM subdirs)
    `, [directoryId]);
    return res.rows.map(row => row.chart);
}

export async function deleteProject(id: string) {
    await pool.query('DELETE FROM projects WHERE id = $1', [id]);
}

export async function countProjectsInDirectory(directoryId: string): Promise<number> {
    const res = await pool.query<{ count: string }>(
        'SELECT COUNT(*) AS count FROM projects WHERE parent_directory = $1',
        [directoryId]
    );
    return parseInt(res.rows[0]?.count ?? '0', 10);
}

export async function countTotalProjectsForDirectoryOwner(directoryId: string): Promise<number> {
    const res = await pool.query<{ count: string }>(`
        SELECT COUNT(*)
        FROM projects
        JOIN directories d ON projects.parent_directory = d.id
        WHERE d.owner = (
            SELECT owner
            FROM directories
            WHERE id = $1
        )
    `, [directoryId]);
    return parseInt(res.rows[0]?.count ?? '0', 10);
}

export async function updateProjectPublic(projectId: string, isPublic: boolean) {
    await pool.query(
        'UPDATE projects SET public = $1 WHERE id = $2',
        [isPublic, projectId]
    );
}
