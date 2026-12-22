#pragma once

#include <algorithm>
#include <array>
#include <vector>

inline std::vector<std::array<float, 4>> FindCloudWinners(const std::array<std::vector<std::array<float, 4>>, 2>& values,
    int stride, int originX, int originY, int rows)
{
    constexpr int start = -16;
    constexpr int columns = 128;
    constexpr int bins = 4;
    constexpr int tableWidth = columns * bins;
    const int tableHeight = rows * bins;
    std::vector<std::array<float, 4>> result(tableWidth * tableHeight * 6);
    for (int y = 0; y < rows; ++y)
        for (int x = 0; x < columns; ++x)
            for (int style = 0; style < 3; ++style)
            {
                std::array<std::array<float, 2>, 9> points{};
                for (int i = 0; i < 9; ++i)
                {
                    const int nx = i % 3 - 1, ny = i / 3 - 1;
                    const int cell = (y + start - originY + ny) * stride + x + start - originX + nx;
                    const auto& entry = values[style == 0 ? 0 : 1][cell];
                    const int component = style == 1 ? 0 : 2;
                    points[i] = {entry[component] * 0.5f + nx, entry[component + 1] * 0.5f + ny};
                }
                for (int by = 0; by < bins; ++by)
                    for (int bx = 0; bx < bins; ++bx)
                    {
                        std::array<std::array<double, 9>, 4> distances{};
                        for (int corner = 0; corner < 4; ++corner)
                        {
                            double px = (bx + (corner & 1)) / double(bins) - 0.5;
                            double py = (by + (corner >> 1)) / double(bins) - 0.5;
                            for (int i = 0; i < 9; ++i)
                            {
                                double dx = points[i][0] - px, dy = points[i][1] - py;
                                distances[corner][i] = dx * dx + dy * dy;
                            }
                        }
                        int index = (style * 2 * tableHeight + y * bins + by) * tableWidth + x * bins + bx;
                        auto& xValues = result[index];
                        auto& yValues = result[index + tableWidth * tableHeight];
                        size_t count = 0;
                        for (int i = 0; i < 9; ++i)
                        {
                            bool dominated = false;
                            for (int j = 0; j < 9 && !dominated; ++j)
                                dominated = std::all_of(distances.begin(), distances.end(),
                                    [i, j](const auto& corner) { return corner[j] + 0.0001 < corner[i]; });
                            if (dominated) continue;
                            if (count < 4)
                            {
                                xValues[count] = points[i][0];
                                yValues[count] = points[i][1];
                            }
                            ++count;
                        }
                        if (count > 4 || count == 0) xValues[3] = -32.0f;
                        else
                            for (size_t i = count; i < 4; ++i)
                            {
                                xValues[i] = xValues[0];
                                yValues[i] = yValues[0];
                            }
                    }
            }
    return result;
}
